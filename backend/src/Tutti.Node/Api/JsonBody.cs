using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;

namespace Tutti.Node.Api;

/// <summary>Reads a JSON request body with a size limit, answering 413 before an oversized body is read (L2-020 AC3).</summary>
public static class JsonBody
{
    public const long DefaultLimit = 128 * 1024;

    public static async Task<(JsonDocument? Document, IResult? Error)> ReadAsync(HttpContext context, long limit = DefaultLimit)
    {
        var sizeFeature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (sizeFeature is { IsReadOnly: false }) sizeFeature.MaxRequestBodySize = limit;
        if (context.Request.ContentLength > limit) return (null, TooLarge(limit));

        try
        {
            await using var limited = new LimitedStream(context.Request.Body, limit);
            return (await JsonDocument.ParseAsync(limited, cancellationToken: context.RequestAborted), null);
        }
        catch (BodyTooLargeException) { return (null, TooLarge(limit)); }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge) { return (null, TooLarge(limit)); }
        catch (JsonException ex)
        {
            return (null, Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not valid JSON", detail: ex.Message));
        }
    }

    private static IResult TooLarge(long limit) =>
        Results.Problem(statusCode: StatusCodes.Status413PayloadTooLarge, title: "Request body too large", detail: $"The limit is {limit / 1024} KiB.");

    private sealed class BodyTooLargeException : Exception;

    /// <summary>Stops reading once more than the limit has been read, whatever the transfer encoding.</summary>
    private sealed class LimitedStream(Stream inner, long limit) : Stream
    {
        private long _read;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => _read; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => Count(inner.Read(buffer, offset, count));

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            Count(await inner.ReadAsync(buffer, cancellationToken));

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        private int Count(int n)
        {
            _read += n;
            if (_read > limit) throw new BodyTooLargeException();
            return n;
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override ValueTask DisposeAsync() => ValueTask.CompletedTask; // the request owns the inner stream
    }
}
