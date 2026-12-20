using System.Net.Sockets;
using System.Text;
using Querify.QnA.Worker.Business.Source.Services;
using Xunit;

namespace Querify.QnA.Worker.Test.IntegrationTests.Tests.Source;

public sealed class ClamAvUploadThreatScannerTests
{
    [Theory]
    [InlineData("stream: OK\0", true)]
    [InlineData("stream: Example FOUND\0", false)]
    [InlineData("stream: size limit ERROR\0", null)]
    [InlineData("stream: OK", null)]
    public async Task StreamsFramedChunksAndRequiresACompleteVerdict(string response, bool? safe)
    {
        if (!Socket.OSSupportsUnixDomainSockets) return;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var path = Path.Combine(Path.GetTempPath(), $"clam-{Guid.NewGuid():N}.sock");
        using var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        listener.Bind(new UnixDomainSocketEndPoint(path));
        listener.Listen(1);
        var scan = new ClamAvUploadThreatScanner(path).ScanAsync(Chunks(), timeout.Token);

        using (var connection = await listener.AcceptAsync(timeout.Token))
        {
            await using var stream = new NetworkStream(connection);
            var expected = "zINSTREAM\0\0\0\0\u0003abc\0\0\0\u0001z\0\0\0\0"u8.ToArray();
            var actual = new byte[expected.Length];
            await stream.ReadExactlyAsync(actual, timeout.Token);
            Assert.Equal(expected, actual);
            await stream.WriteAsync(Encoding.UTF8.GetBytes(response), timeout.Token);
        }

        if (safe.HasValue) Assert.Equal(safe.Value, (await scan).IsSafe);
        else await Assert.ThrowsAsync<InvalidDataException>(() => scan);
    }

    private static async IAsyncEnumerable<ReadOnlyMemory<byte>> Chunks()
    {
        yield return "abc"u8.ToArray();
        await Task.Yield();
        yield return "z"u8.ToArray();
    }
}
