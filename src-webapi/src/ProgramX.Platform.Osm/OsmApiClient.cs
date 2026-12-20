using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using ProgramX.Domain.Scouts;
using ProgramX.Platform.Osm.Model;

namespace ProgramX.Platform.Osm;

public sealed class OsmDownload : IAsyncDisposable
{
    private readonly HttpResponseMessage _response;

    internal OsmDownload(HttpResponseMessage response, Stream content, string? contentType, long? length)
    {
        _response = response;
        Content = content;
        ContentType = contentType;
        Length = length;
    }

    public Stream Content { get; }
    public string? ContentType { get; }
    public long? Length { get; }

    public async ValueTask DisposeAsync()
    {
        await Content.DisposeAsync();
        _response.Dispose();
    }
}

public interface IOsmApiClient
{
    /// <summary>GETs <paramref name="pathAndQuery"/> from OSM and parses the JSON. The caller owns the document.</summary>
    Task<JsonDocument> GetJsonAsync(string operation, string pathAndQuery, CancellationToken cancellationToken);

    Task<OsmDownload> GetDownloadAsync(string operation, string pathAndQuery, CancellationToken cancellationToken);
}

public sealed class OsmApiClient : IOsmApiClient
{
    public const string HttpClientName = "osm";
    private const int MaxJsonBytes = 8 * 1024 * 1024;

    private readonly HttpClient _http;
    private readonly OsmOptions _options;

    public OsmApiClient(HttpClient http, IOptions<OsmOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public async Task<JsonDocument> GetJsonAsync(string operation, string pathAndQuery, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(operation, pathAndQuery, cancellationToken);
        ThrowForStatus(response);

        try
        {
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var buffer = new MemoryStream();
            await body.CopyToAsync(new LimitedWriteStream(buffer, MaxJsonBytes), cancellationToken);
            return ParseTolerant(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
        }
        catch (JsonException ex)
        {
            throw new ScoutsContentException(ScoutsFailureKind.InvalidResponse, inner: ex);
        }
        catch (HttpRequestException ex)
        {
            throw new ScoutsContentException(ScoutsFailureKind.Unavailable, inner: ex);
        }
        catch (IOException ex)
        {
            throw new ScoutsContentException(ScoutsFailureKind.Unavailable, inner: ex);
        }
    }

    public async Task<OsmDownload> GetDownloadAsync(string operation, string pathAndQuery, CancellationToken cancellationToken)
    {
        var response = await SendAsync(operation, pathAndQuery, cancellationToken);
        try
        {
            ThrowForStatus(response);
            var length = response.Content.Headers.ContentLength;
            if (length > _options.MaxDownloadBytes)
            {
                throw new ScoutsContentException(ScoutsFailureKind.InvalidResponse);
            }

            var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return new OsmDownload(response, new LimitedReadStream(stream, _options.MaxDownloadBytes),
                response.Content.Headers.ContentType?.MediaType, length);
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    internal static TimeSpan? ParseRetryAfter(HttpResponseMessage response)
    {
        var header = response.Headers.RetryAfter;
        if (header?.Delta is { } delta && delta >= TimeSpan.Zero)
        {
            return delta;
        }
        if (header?.Date is { } date)
        {
            var wait = date - DateTimeOffset.UtcNow;
            return wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
        }
        return null;
    }

    private async Task<HttpResponseMessage> SendAsync(string operation, string pathAndQuery, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(_options.BaseUrl), pathAndQuery));
        request.Options.Set(OsmRequestOptions.Operation, operation);
        request.Options.Set(OsmRequestOptions.CorrelationId, Guid.NewGuid());
        request.Options.Set(OsmRequestOptions.Attempt, 1);
        try
        {
            return await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        finally
        {
            request.Dispose();
        }
    }

    private static void ThrowForStatus(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        throw response.StatusCode switch
        {
            HttpStatusCode.TooManyRequests => new ScoutsContentException(ScoutsFailureKind.RateLimited, ParseRetryAfter(response)),
            // An upstream auth failure is an operational problem, not evidence the visitor lacks access.
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new ScoutsContentException(ScoutsFailureKind.NotConfigured),
            HttpStatusCode.GatewayTimeout or HttpStatusCode.RequestTimeout => new ScoutsContentException(ScoutsFailureKind.Timeout),
            _ when (int)response.StatusCode >= 500 => new ScoutsContentException(ScoutsFailureKind.Unavailable),
            _ => new ScoutsContentException(ScoutsFailureKind.InvalidResponse)
        };
    }

    // Some OSM endpoints return JavaScript such as `var data_holder = {...};` rather than clean JSON.
    private static JsonDocument ParseTolerant(ReadOnlySpan<byte> bytes)
    {
        var start = bytes.IndexOfAny((byte)'{', (byte)'[');
        var end = bytes.LastIndexOfAny((byte)'}', (byte)']');
        if (start < 0 || end < start)
        {
            throw new JsonException("No JSON payload.");
        }
        return JsonDocument.Parse(bytes[start..(end + 1)].ToArray());
    }

    private sealed class LimitedWriteStream : Stream
    {
        private readonly Stream _inner;
        private readonly long _limit;
        private long _written;

        public LimitedWriteStream(Stream inner, long limit)
        {
            _inner = inner;
            _limit = limit;
        }

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            _written += buffer.Length;
            if (_written > _limit)
            {
                throw new ScoutsContentException(ScoutsFailureKind.InvalidResponse);
            }
            _inner.Write(buffer);
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Write(buffer.Span);
            return ValueTask.CompletedTask;
        }
    }
}

/// <summary>Enforces the maximum download size while streaming.</summary>
internal sealed class LimitedReadStream : Stream
{
    private readonly Stream _inner;
    private readonly long _limit;
    private long _read;

    public LimitedReadStream(Stream inner, long limit)
    {
        _inner = inner;
        _limit = limit;
    }

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override int Read(byte[] buffer, int offset, int count) => Track(_inner.Read(buffer, offset, count));

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        Track(await _inner.ReadAsync(buffer, cancellationToken));

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
        }
        base.Dispose(disposing);
    }

    private int Track(int count)
    {
        _read += count;
        if (_read > _limit)
        {
            throw new ScoutsContentException(ScoutsFailureKind.InvalidResponse);
        }
        return count;
    }
}
