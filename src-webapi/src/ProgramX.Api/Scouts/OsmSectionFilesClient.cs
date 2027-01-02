using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using ProgramX.Api.Osm;

namespace ProgramX.Api.Scouts;

/// <summary>A file in the configured OSM section's document area.</summary>
public sealed record ScoutsSectionFile(string Id, string Name, long SizeBytes);

public sealed record ScoutsSectionDownload(string Name, byte[] Content);

public interface IOsmSectionFilesClient
{
    Task<IReadOnlyList<ScoutsSectionFile>> GetFilesAsync(CancellationToken cancellationToken);
    Task<ScoutsSectionDownload?> GetFileAsync(string id, CancellationToken cancellationToken);
    Task<IReadOnlyList<ScoutsSectionFile>> GetActivityFilesAsync(string type, string id, CancellationToken cancellationToken);
    Task<ScoutsSectionDownload?> GetActivityFileAsync(string type, string id, string fileId, CancellationToken cancellationToken);
}

public sealed class OsmSectionFilesClient(HttpClient httpClient, IOsmTokenClient tokens, IConfiguration configuration,
    ILogger<OsmSectionFilesClient> logger) : IOsmSectionFilesClient
{
    private const int MaxDownloadBytes = 25 * 1024 * 1024;
    private const int MaxManifestBytes = 2 * 1024 * 1024;
    private const string Endpoint = "https://www.onlinescoutmanager.co.uk/ext/mymember/attachments/";
    private static readonly SemaphoreSlim Limit = new(3, 3);

    public async Task<IReadOnlyList<ScoutsSectionFile>> GetFilesAsync(CancellationToken cancellationToken)
    {
        return await ExecuteAsync(async (section, token, ct) =>
            (await ManifestAsync(SectionSource(section), token, ct)).Select(x => x.File).ToArray(), cancellationToken);
    }

    public async Task<ScoutsSectionDownload?> GetFileAsync(string id, CancellationToken cancellationToken)
    {
        if (!IsValidFileId(id))
            return null;
        return await ExecuteAsync((section, token, ct) => DownloadAsync(SectionSource(section), id, token, ct), cancellationToken);
    }

    public async Task<IReadOnlyList<ScoutsSectionFile>> GetActivityFilesAsync(string type, string id, CancellationToken cancellationToken) =>
        await ExecuteAsync(async (section, token, ct) =>
            (await ManifestAsync(ActivitySource(section, type, id), token, ct)).Select(x => x.File).ToArray(), cancellationToken);

    public async Task<ScoutsSectionDownload?> GetActivityFileAsync(string type, string id, string fileId, CancellationToken cancellationToken)
    {
        if (!IsValidFileId(fileId))
            return null;
        return await ExecuteAsync((section, token, ct) => DownloadAsync(ActivitySource(section, type, id), fileId, token, ct), cancellationToken);
    }

    private async Task<ScoutsSectionDownload?> DownloadAsync(FileSource source, string id, string token, CancellationToken cancellationToken)
    {
        var file = (await ManifestAsync(source, token, cancellationToken)).SingleOrDefault(x => x.File.Id == id);
        if (file is null)
            return null;
        if (file.File.SizeBytes > MaxDownloadBytes)
            throw new OsmTokenException(StatusCodes.Status413PayloadTooLarge);

        var query = new Dictionary<string, string?>(source.Query)
        {
            ["action"] = source.GetAction,
            ["file_b64"] = source.UrlSafePath
                ? WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(file.Path))
                : Convert.ToBase64String(Encoding.UTF8.GetBytes(file.Path)),
            ["_bypass_service_worker"] = "1"
        };
        var bytes = await RequestAsync(source.Endpoint, query, token,
            source.UrlSafePath ? "activity_file_download" : "section_file_download", MaxDownloadBytes, true, cancellationToken);
        if (bytes.LongLength != file.File.SizeBytes)
        {
            logger.LogWarning("OSM file length did not match its manifest.");
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        }
        return new ScoutsSectionDownload(file.File.Name, bytes);
    }

    private async Task<T> ExecuteAsync<T>(Func<string, string, CancellationToken, Task<T>> action, CancellationToken cancellationToken)
    {
        var section = configuration["Osm:SectionId"];
        if (string.IsNullOrWhiteSpace(section) || !section.All(char.IsAsciiDigit))
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
        if (!await Limit.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken))
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable, transient: true);
        try
        {
            var token = await tokens.GetAccessTokenAsync(cancellationToken);
            return await action(section, token, cancellationToken);
        }
        finally
        {
            Limit.Release();
        }
    }

    private async Task<IReadOnlyList<ManifestFile>> ManifestAsync(FileSource source, string token, CancellationToken cancellationToken)
    {
        var query = new Dictionary<string, string?>(source.Query) { ["action"] = source.ManifestAction };
        if (source.IncludeManifestPath)
            query["path_b64"] = "Lw";
        var bytes = await RequestAsync(source.Endpoint, query, token, source.Operation + "_manifest", MaxManifestBytes, false, cancellationToken);
        try
        {
            using var document = JsonDocument.Parse(bytes);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("status", out var status))
                throw InvalidManifest("missing status");
            if (status.ValueKind != JsonValueKind.True)
            {
                if (status.ValueKind == JsonValueKind.False)
                    throw RejectedManifest(source, root);
                throw InvalidManifest("invalid status");
            }
            if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object ||
                !data.TryGetProperty("manifest", out var manifest))
                throw InvalidManifest("missing manifest");
            if (manifest.ValueKind == JsonValueKind.Array && manifest.GetArrayLength() == 0)
                return [];
            if (manifest.ValueKind != JsonValueKind.Object)
                throw InvalidManifest("invalid manifest type");

            var files = new List<ManifestFile>();
            var ids = new HashSet<long>();
            foreach (var item in manifest.EnumerateObject())
            {
                var value = item.Value;
                if (files.Count >= 1000)
                    throw InvalidManifest("file limit exceeded");
                if (value.ValueKind != JsonValueKind.Object)
                    throw InvalidManifest("invalid entry");
                if (!value.TryGetProperty("upload_id", out var id) || id.ValueKind != JsonValueKind.Number ||
                    !id.TryGetInt64(out var number) || number <= 0)
                    throw InvalidManifest("invalid upload id");
                if (!ids.Add(number))
                    throw InvalidManifest("duplicate upload id");
                if (!value.TryGetProperty("path", out var pathValue) || pathValue.ValueKind != JsonValueKind.String ||
                    !value.TryGetProperty("name", out var nameValue) || nameValue.ValueKind != JsonValueKind.String)
                    throw InvalidManifest("invalid path or name");
                if (!value.TryGetProperty("bytes", out var sizeValue) || sizeValue.ValueKind != JsonValueKind.Number ||
                    !sizeValue.TryGetInt64(out var size) || size < 0)
                    throw InvalidManifest("invalid file size");
                var path = pathValue.GetString()!;
                var name = nameValue.GetString()!;
                if (path != item.Name || !path.StartsWith('/') || path.Contains('\\') ||
                    path.Split('/').Skip(1).Any(part => string.IsNullOrEmpty(part) || part is "." or "..") ||
                    path.Any(char.IsControl) || name != path.Split('/')[^1] || name.Length > 255)
                    throw InvalidManifest("path or name did not pass validation");
                files.Add(new ManifestFile(new ScoutsSectionFile(number.ToString(System.Globalization.CultureInfo.InvariantCulture), name, size), path));
            }
            return files;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            logger.LogWarning("OSM files manifest was invalid.");
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        }
    }

    private OsmTokenException InvalidManifest(string reason)
    {
        logger.LogWarning("OSM files manifest was invalid: {Reason}.", reason);
        return new OsmTokenException(StatusCodes.Status502BadGateway);
    }

    private OsmTokenException RejectedManifest(FileSource source, JsonElement root)
    {
        var hasError = root.TryGetProperty("error", out var error);
        var kind = hasError ? error.ValueKind.ToString() : "Missing";
        var code = hasError ? SafeErrorCode(error) : "not-provided";
        var hint = hasError ? ErrorHint(error) : "unavailable";
        logger.LogWarning(
            "OSM files manifest was invalid: status false. Operation: {Operation}; error type: {ErrorType}; code: {ErrorCode}; hint: {ErrorHint}.",
            source.Operation, kind, code, hint);
        return new OsmTokenException(StatusCodes.Status502BadGateway);
    }

    private static string SafeErrorCode(JsonElement error)
    {
        var value = error;
        if (error.ValueKind == JsonValueKind.Object && !error.TryGetProperty("code", out value))
            return "not-provided";
        if (value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return "not-provided";
        if (value.ValueKind != JsonValueKind.String)
            return "unrecognized";
        var code = value.GetString();
        if (code is "access_denied" or "insufficient_scope" or "invalid_scope" or "invalid_request" or "unauthorized_client")
            return code;
        const string prefix = "access-error-";
        if (code is not null && code.StartsWith(prefix, StringComparison.Ordinal) &&
            code.Length > prefix.Length && code.Length <= prefix.Length + 3 &&
            code.AsSpan(prefix.Length).IndexOfAnyExceptInRange('0', '9') < 0)
            return code;
        return "unrecognized";
    }

    private static string ErrorHint(JsonElement error)
    {
        var value = error;
        if (error.ValueKind == JsonValueKind.Object && !error.TryGetProperty("message", out value))
            return "unavailable";
        if (value.ValueKind != JsonValueKind.String || value.GetString() is not { } message)
            return "unavailable";
        if (message.Contains("scope", StringComparison.OrdinalIgnoreCase))
            return "scope-related";
        if (message.Contains("permission", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("access denied", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("unauthoriz", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("forbidden", StringComparison.OrdinalIgnoreCase))
            return "access-related";
        if (message.Contains("not found", StringComparison.OrdinalIgnoreCase))
            return "not-found-related";
        if (message.Contains("invalid", StringComparison.OrdinalIgnoreCase))
            return "invalid-request-related";
        return "unclassified";
    }

    private async Task<byte[]> RequestAsync(string endpoint, Dictionary<string, string?> query, string token, string operation, int maximum, bool isDownload,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, QueryHelpers.AddQueryString(endpoint, query));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        var correlation = Guid.NewGuid();
        var timer = Stopwatch.StartNew();
        int? status = null;
        var outcome = "failure";
        string? retryAfter = null;
        logger.LogInformation("OSM request started: {CorrelationId} {Operation} {Method} {Attempt}", correlation, operation, "GET", 1);
        try
        {
            using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            status = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
            {
                retryAfter = response.StatusCode == HttpStatusCode.TooManyRequests ? response.Headers.RetryAfter?.ToString() : null;
                throw new OsmTokenException(response.StatusCode == HttpStatusCode.TooManyRequests
                    ? StatusCodes.Status429TooManyRequests : StatusCodes.Status502BadGateway, retryAfter,
                    response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500);
            }
            if (response.Content.Headers.ContentLength > maximum)
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var output = new MemoryStream();
            var buffer = new byte[81920];
            int count;
            while ((count = await stream.ReadAsync(buffer, timeout.Token)) > 0)
            {
                if (output.Length + count > maximum)
                    throw new OsmTokenException(StatusCodes.Status502BadGateway);
                await output.WriteAsync(buffer.AsMemory(0, count), timeout.Token);
            }
            if (isDownload &&
                string.Equals(response.Content.Headers.ContentType?.MediaType, "application/json", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    using var json = JsonDocument.Parse(output.ToArray());
                    if (json.RootElement.ValueKind == JsonValueKind.Object &&
                        json.RootElement.TryGetProperty("status", out var result) && result.ValueKind == JsonValueKind.False)
                        throw new OsmTokenException(StatusCodes.Status502BadGateway);
                }
                catch (JsonException)
                {
                    throw new OsmTokenException(StatusCodes.Status502BadGateway);
                }
            }
            outcome = "success";
            return output.ToArray();
        }
        catch (HttpRequestException)
        {
            outcome = "transport_error";
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable, transient: true);
        }
        catch (IOException)
        {
            outcome = "transport_error";
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable, transient: true);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            outcome = "timeout";
            throw new OsmTokenException(StatusCodes.Status504GatewayTimeout, transient: true);
        }
        catch (OperationCanceledException)
        {
            outcome = "cancelled";
            throw;
        }
        finally
        {
            logger.LogInformation("OSM request completed: {CorrelationId} {Operation} {Method} {Attempt} {StatusCode} {Outcome} {RetryAfter} {DurationMs}",
                correlation, operation, "GET", 1, status, outcome, retryAfter, timer.ElapsedMilliseconds);
        }
    }

    private static FileSource SectionSource(string section) => new(Endpoint,
        new() { ["id"] = "section", ["section_id"] = section, ["temp"] = "false" },
        "manifest", "get", "section_files", false, false);

    private static FileSource ActivitySource(string section, string type, string id)
    {
        if ((type != "meeting" && type != "event") || string.IsNullOrEmpty(id) || id.Length > 20 || !id.All(char.IsAsciiDigit))
            throw new ArgumentException("Invalid activity type or ID.");
        var meeting = type == "meeting";
        return new FileSource(
            meeting ? "https://www.onlinescoutmanager.co.uk/ext/programme/" : "https://www.onlinescoutmanager.co.uk/ext/events/event/",
            new() { ["id"] = id, ["section_id"] = section, ["temp"] = "false",
                [meeting ? "evening_id" : "event_id"] = id, ["upload_mode"] = meeting ? "programme" : "public" },
            meeting ? "programmeAttachmentsManifest" : "eventAttachmentsManifest",
            meeting ? "programmeAttachmentsGet" : "eventAttachmentsGet", "activity_files", true, true);
    }

    private static bool IsValidFileId(string id) =>
        long.TryParse(id, out var number) && number > 0 &&
        id == number.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private sealed record ManifestFile(ScoutsSectionFile File, string Path);
    private sealed record FileSource(string Endpoint, Dictionary<string, string?> Query, string ManifestAction, string GetAction,
        string Operation, bool UrlSafePath, bool IncludeManifestPath);
}
