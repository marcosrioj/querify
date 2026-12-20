using Querify.QnA.Worker.Business.Source.Abstractions;
using Querify.QnA.Worker.Business.Source.Models;

namespace Querify.QnA.Worker.Business.Source.Services;

public sealed class NoopUploadThreatScanner : IUploadThreatScanner
{
    public async Task<UploadThreatScanResult> ScanAsync(
        IAsyncEnumerable<ReadOnlyMemory<byte>> chunks, CancellationToken cancellationToken)
    {
        await foreach (var _ in chunks.WithCancellation(cancellationToken)) { }
        return UploadThreatScanResult.Safe();
    }
}
