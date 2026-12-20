using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using Querify.QnA.Worker.Business.Source.Abstractions;
using Querify.QnA.Worker.Business.Source.Models;

namespace Querify.QnA.Worker.Business.Source.Services;

public sealed class ClamAvUploadThreatScanner(string socketPath) : IUploadThreatScanner
{
    public async Task<UploadThreatScanResult> ScanAsync(
        IAsyncEnumerable<ReadOnlyMemory<byte>> chunks, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        var token = timeout.Token;
        using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), token);
        await using var stream = new NetworkStream(socket);

        // clamd INSTREAM uses network-order chunk lengths, a zero-length terminator and a NUL-delimited reply.
        await stream.WriteAsync("zINSTREAM\0"u8.ToArray(), token);
        var length = new byte[4];
        await foreach (var chunk in chunks.WithCancellation(token))
        {
            BinaryPrimitives.WriteInt32BigEndian(length, chunk.Length);
            await stream.WriteAsync(length, token);
            await stream.WriteAsync(chunk, token);
        }
        await stream.WriteAsync(new byte[4], token);

        var response = new byte[4096];
        var count = 0;
        while (count < response.Length)
        {
            var read = await stream.ReadAsync(response.AsMemory(count), token);
            if (read == 0) break;
            count += read;
            if (response[count - 1] != 0) continue;

            var verdict = Encoding.UTF8.GetString(response, 0, count - 1);
            if (verdict == "stream: OK") return UploadThreatScanResult.Safe();
            if (verdict.StartsWith("stream: ", StringComparison.Ordinal) &&
                verdict.EndsWith(" FOUND", StringComparison.Ordinal))
                return UploadThreatScanResult.Unsafe("ClamAV detected a threat.");
            break;
        }

        throw new InvalidDataException("ClamAV did not return a valid verdict.");
    }
}
