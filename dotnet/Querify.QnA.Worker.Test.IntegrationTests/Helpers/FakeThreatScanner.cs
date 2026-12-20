using Querify.QnA.Worker.Business.Source.Abstractions;
using Querify.QnA.Worker.Business.Source.Models;

namespace Querify.QnA.Worker.Test.IntegrationTests.Helpers;

public sealed class FakeThreatScanner(bool isSafe = true) : IUploadThreatScanner
{
    public async Task<UploadThreatScanResult> ScanAsync(
        IAsyncEnumerable<ReadOnlyMemory<byte>> chunks, CancellationToken cancellationToken)
    {
        await foreach (var _ in chunks.WithCancellation(cancellationToken)) { }
        return isSafe
            ? UploadThreatScanResult.Safe()
            : UploadThreatScanResult.Unsafe("test threat");
    }
}
