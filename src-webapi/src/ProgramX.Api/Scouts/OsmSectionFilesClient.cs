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
            (await ManifestAsync(section, token, ct)).Select(x => x.File).ToArray(), cancellationToken);
    }

    public async Task<ScoutsSectionDownload?> GetFileAsync(string id, CancellationToken cancellationToken)
    {
        if (!long.TryParse(id, out var fileId) || fileId <= 0 || id != fileId.ToString(System.Globalization.CultureInfo.InvariantCulture))
            return null;

        return await ExecuteAsync(async (section, token, ct) =>
        {
            var file = (await ManifestAsync(section, token, ct)).SingleOrDefault(x => x.File.Id == id);
            if (file is null)
                return null;
            if (file.File.SizeBytes > MaxDownloadBytes)
                throw new OsmTokenException(StatusCodes.Status413PayloadTooLarge);

            var query = CommonQuery(section);
            query["action"] = "get";
            query["file_b64"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(file.Path));
            query["_bypass_service_worker"] = "1";
            var bytes = await RequestAsync(query, token, "section_file_download", MaxDownloadBytes, ct);
            if (bytes.LongLength != file.File.SizeBytes)
            {
                logger.LogWarning("OSM section file length did not match its manifest.");
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            }
            return new ScoutsSectionDownload(file.File.Name, bytes);
        }, cancellationToken);
    }

    private async Task<T> ExecuteAsync<T>(Func<string, string, CancellationToken, Task<T>> action, CancellationToken cancellationToken)
    {
        var section = configuration["Osm:SectionId"];
        if (string.IsNullOrWhiteSpace(section) || !section.All(char.IsAsciiDigit))
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
        if (!await Limit.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken))
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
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

    private async Task<IReadOnlyList<ManifestFile>> ManifestAsync(string section, string token, CancellationToken cancellationToken)
    {
        var query = CommonQuery(section);
        query["action"] = "manifest";
        query["path_b64"] = "Lw";
        var bytes = await RequestAsync(query, token, "section_files_manifest", MaxManifestBytes, cancellationToken);
        try
        {
            using var document = JsonDocument.Parse(bytes);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("status", out var status) ||
                status.ValueKind != JsonValueKind.True || !root.TryGetProperty("data", out var data) ||
                data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("manifest", out var manifest))
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            if (manifest.ValueKind == JsonValueKind.Array && manifest.GetArrayLength() == 0)
                return [];
            if (manifest.ValueKind != JsonValueKind.Object)
                throw new OsmTokenException(StatusCodes.Status502BadGateway);

            var files = new List<ManifestFile>();
            var ids = new HashSet<long>();
            foreach (var item in manifest.EnumerateObject())
            {
                var value = item.Value;
                if (files.Count >= 1000 || value.ValueKind != JsonValueKind.Object ||
                    !value.TryGetProperty("upload_id", out var id) || !id.TryGetInt64(out var number) || number <= 0 || !ids.Add(number) ||
                    !value.TryGetProperty("path", out var pathValue) || pathValue.ValueKind != JsonValueKind.String ||
                    !value.TryGetProperty("name", out var nameValue) || nameValue.ValueKind != JsonValueKind.String ||
                    !value.TryGetProperty("bytes", out var sizeValue) || !sizeValue.TryGetInt64(out var size) || size < 0)
                    throw new OsmTokenException(StatusCodes.Status502BadGateway);
                var path = pathValue.GetString()!;
                var name = nameValue.GetString()!;
                if (path != item.Name || !path.StartsWith('/') || path.Contains('\\') ||
                    path.Split('/').Skip(1).Any(part => string.IsNullOrEmpty(part) || part is "." or "..") ||
                    path.Any(char.IsControl) || name != path.Split('/')[^1] || name.Length > 255)
                    throw new OsmTokenException(StatusCodes.Status502BadGateway);
                files.Add(new ManifestFile(new ScoutsSectionFile(number.ToString(System.Globalization.CultureInfo.InvariantCulture), name, size), path));
            }
            return files;
        }
        catch (OsmTokenException)
        {
            logger.LogWarning("OSM section files manifest was invalid or access was denied.");
            throw;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            logger.LogWarning("OSM section files manifest was invalid.");
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        }
    }

    private async Task<byte[]> RequestAsync(Dictionary<string, string?> query, string token, string operation, int maximum,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, QueryHelpers.AddQueryString(Endpoint, query));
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
                    ? StatusCodes.Status429TooManyRequests : StatusCodes.Status502BadGateway, retryAfter);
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
            if (operation == "section_file_download" &&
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
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
        }
        catch (IOException)
        {
            outcome = "transport_error";
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            outcome = "timeout";
            throw new OsmTokenException(StatusCodes.Status504GatewayTimeout);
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

    private static Dictionary<string, string?> CommonQuery(string section) => new()
    {
        ["id"] = "section", ["section_id"] = section, ["temp"] = "false"
    };

    private sealed record ManifestFile(ScoutsSectionFile File, string Path);
}
