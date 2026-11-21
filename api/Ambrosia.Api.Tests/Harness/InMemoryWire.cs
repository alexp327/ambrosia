using System.Buffers;
using System.IO.Pipelines;
using System.Net;
using System.Text;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// A real <see cref="SocketsHttpHandler"/> whose connections are in-memory
/// pipes to a <see cref="StubTransport"/>, never sockets. The runtime traces
/// and meters an outbound call only from inside the socket handler, so a stub
/// installed in its place leaves no span; this keeps the socket handler and
/// replaces only the connection under it. Whatever host a request names,
/// nothing is dialled, so ADR-0009 holds: the far end is still a stub in this
/// process.
/// </summary>
public static class InMemoryWire
{
    public static SocketsHttpHandler To(StubTransport stub) => new()
    {
        ConnectCallback = (_, _) =>
        {
            var toServer = new Pipe();
            var toClient = new Pipe();
            // The connection outlives the connect call, so its token does not
            // govern it; the far end stops when the client closes the pipe.
            _ = Task.Run(() => ServeAsync(toServer.Reader, toClient.Writer, stub, CancellationToken.None));
            return ValueTask.FromResult<Stream>(
                new DuplexStream(toClient.Reader.AsStream(), toServer.Writer.AsStream()));
        },
    };

    /// <summary>
    /// HTTP/1.1, one request after another on the connection, bodies by
    /// Content-Length only: what the catalogue clients send, and no more.
    /// </summary>
    private static async Task ServeAsync(
        PipeReader input,
        PipeWriter output,
        StubTransport stub,
        CancellationToken cancellationToken)
    {
        using var invoker = new HttpMessageInvoker(stub, disposeHandler: false);
        try
        {
            while (await ReadHeadAsync(input, cancellationToken) is { } head)
            {
                var lines = head.Split("\r\n");
                var requestLine = lines[0].Split(' ');
                var headers = lines.Skip(1)
                    .Select(line => line.Split(':', 2))
                    .Select(parts => (Name: parts[0].Trim(), Value: parts[1].Trim()))
                    .ToArray();
                var host = headers.First(h => h.Name.Equals("Host", StringComparison.OrdinalIgnoreCase)).Value;
                var request = new HttpRequestMessage(new HttpMethod(requestLine[0]), new Uri($"http://{host}{requestLine[1]}"));

                var length = headers
                    .Where(h => h.Name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                    .Select(h => int.Parse(h.Value))
                    .FirstOrDefault();
                if (length > 0)
                {
                    var result = await input.ReadAtLeastAsync(length, cancellationToken);
                    request.Content = new ByteArrayContent(result.Buffer.Slice(0, length).ToArray());
                    input.AdvanceTo(result.Buffer.GetPosition(length));
                }

                foreach (var (name, value) in headers)
                {
                    if (!request.Headers.TryAddWithoutValidation(name, value))
                    {
                        request.Content?.Headers.TryAddWithoutValidation(name, value);
                    }
                }

                using var response = await invoker.SendAsync(request, cancellationToken);
                var body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
                var written = new StringBuilder($"HTTP/1.1 {(int)response.StatusCode} {response.ReasonPhrase ?? response.StatusCode.ToString()}\r\n");
                foreach (var (name, values) in response.Headers.Concat(response.Content.Headers))
                {
                    if (!name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                    {
                        written.Append($"{name}: {string.Join(", ", values)}\r\n");
                    }
                }

                written.Append($"Content-Length: {body.Length}\r\n\r\n");
                await output.WriteAsync(Encoding.ASCII.GetBytes(written.ToString()), cancellationToken);
                await output.WriteAsync(body, cancellationToken);
            }
        }
        finally
        {
            await output.CompleteAsync();
            await input.CompleteAsync();
        }
    }

    private static async Task<string?> ReadHeadAsync(PipeReader input, CancellationToken cancellationToken)
    {
        var end = Encoding.ASCII.GetBytes("\r\n\r\n");
        while (true)
        {
            var result = await input.ReadAsync(cancellationToken);
            var buffer = result.Buffer;
            var bytes = buffer.ToArray();
            var at = bytes.AsSpan().IndexOf(end);
            if (at >= 0)
            {
                input.AdvanceTo(buffer.GetPosition(at + end.Length));
                return Encoding.ASCII.GetString(bytes, 0, at);
            }

            if (result.IsCompleted)
            {
                return null;
            }

            input.AdvanceTo(buffer.Start, buffer.End);
        }
    }

    /// <summary>One stream to read the far end's replies from and another to write requests to.</summary>
    private sealed class DuplexStream(Stream reading, Stream writing) : Stream
    {
        public override bool CanRead => true;
        public override bool CanWrite => true;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => reading.Read(buffer, offset, count);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            reading.ReadAsync(buffer, cancellationToken);

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            reading.ReadAsync(buffer, offset, count, cancellationToken);

        public override void Write(byte[] buffer, int offset, int count) => writing.Write(buffer, offset, count);

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            writing.WriteAsync(buffer, cancellationToken);

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            writing.WriteAsync(buffer, offset, count, cancellationToken);

        public override void Flush() => writing.Flush();

        public override Task FlushAsync(CancellationToken cancellationToken) => writing.FlushAsync(cancellationToken);

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                reading.Dispose();
                writing.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
