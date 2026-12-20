using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Querify.Models.QnA.Enums;
using Querify.QnA.Common.Domain.BusinessRules.Sources;
using Querify.QnA.Common.Domain.Options;
using Querify.QnA.Common.Domain.Entities;
using Querify.QnA.Worker.Business.Source.Commands.VerifyUploadedSource;
using Querify.QnA.Worker.Test.IntegrationTests.Helpers;
using Xunit;

namespace Querify.QnA.Worker.Test.IntegrationTests.Tests.Source;

public class VerifyUploadedSourceCommandHandlerTests
{
    [Fact]
    public async Task HappyPath_CopiesStagingToVerifiedDeletesStagingAndTransitionsToVerified()
    {
        using var context = TestContext.Create();
        var storage = new FakeObjectStorage();
        var content = "%PDF-1.7 test"u8.ToArray();
        var source = await SeedUploadedSourceAsync(context, storage, content);
        source.Checksum = BuildSha256(content);
        await context.DbContext.SaveChangesAsync();
        var statusEvents = new CapturingSourceUploadStatusChangedEventPublisher();
        var handler = CreateHandler(context, storage, statusEvents: statusEvents);

        await handler.Handle(new VerifyUploadedSourceCommand
        {
            TenantId = context.SessionService.TenantId,
            SourceId = source.Id,
            StorageKey = source.StorageKey!
        }, CancellationToken.None);

        Assert.Equal(SourceUploadStatus.Verified, source.UploadStatus);
        Assert.True(SourceStorageKey.IsVerifiedKey(source.StorageKey));
        Assert.Equal(1, storage.ReadCount);
        Assert.Equal(SourceStorageKey.ToLocator(source.StorageKey!), source.Locator);
        Assert.Contains(storage.CopiedKeys, item => item.DestinationKey == source.StorageKey);
        Assert.Contains(storage.DeletedKeys, key => SourceStorageKey.IsStagingKey(key, source.TenantId, source.Id));
        var statusEvent = Assert.Single(statusEvents.PublishedEvents);
        Assert.Equal(SourceUploadStatus.Verified, statusEvent.UploadStatus);
        Assert.Equal(source.Id, statusEvent.SourceId);
        Assert.Equal(context.SessionService.TenantId, statusEvent.TenantId);
    }

    [Fact]
    public async Task StorageKeyFromAnotherTenant_IsNeverOpenedOrDeleted()
    {
        using var context = TestContext.Create();
        var storage = new FakeObjectStorage();
        var content = "%PDF-1.7 test"u8.ToArray();
        var source = await SeedUploadedSourceAsync(context, storage, content);
        source.StorageKey = SourceStorageKey.BuildStagingKey(Guid.NewGuid(), source.Id, "manual.pdf");
        storage.Put(source.StorageKey, content, "application/pdf");
        await context.DbContext.SaveChangesAsync();

        await CreateHandler(context, storage).Handle(new VerifyUploadedSourceCommand
        {
            TenantId = source.TenantId, SourceId = source.Id, StorageKey = source.StorageKey
        }, default);

        Assert.Equal(SourceUploadStatus.Failed, source.UploadStatus);
        Assert.Equal(0, storage.ReadCount);
        Assert.Empty(storage.DeletedKeys);
        Assert.Empty(storage.CopiedKeys);
    }

    [Fact]
    public async Task ChecksumMismatch_TransitionsToFailed()
    {
        using var context = TestContext.Create();
        var storage = new FakeObjectStorage();
        var source = await SeedUploadedSourceAsync(context, storage, "%PDF-1.7 test"u8.ToArray());
        source.Checksum = "sha256:0000";
        await context.DbContext.SaveChangesAsync();
        var statusEvents = new CapturingSourceUploadStatusChangedEventPublisher();
        var handler = CreateHandler(context, storage, statusEvents: statusEvents);

        await handler.Handle(new VerifyUploadedSourceCommand
        {
            TenantId = context.SessionService.TenantId,
            SourceId = source.Id,
            StorageKey = source.StorageKey!
        }, CancellationToken.None);

        Assert.Equal(SourceUploadStatus.Failed, source.UploadStatus);
        Assert.Contains(source.StorageKey!, storage.DeletedKeys);
        var statusEvent = Assert.Single(statusEvents.PublishedEvents);
        Assert.Equal(SourceUploadStatus.Failed, statusEvent.UploadStatus);
    }

    [Fact]
    public async Task MagicBytesMismatch_TransitionsToFailed()
    {
        using var context = TestContext.Create();
        var storage = new FakeObjectStorage();
        var source = await SeedUploadedSourceAsync(context, storage, "not a pdf"u8.ToArray());
        var handler = CreateHandler(context, storage);

        await handler.Handle(new VerifyUploadedSourceCommand
        {
            TenantId = context.SessionService.TenantId,
            SourceId = source.Id,
            StorageKey = source.StorageKey!
        }, CancellationToken.None);

        Assert.Equal(SourceUploadStatus.Failed, source.UploadStatus);
        Assert.Contains(source.StorageKey!, storage.DeletedKeys);
    }

    [Fact]
    public async Task MalwareDetected_TransitionsToQuarantined()
    {
        using var context = TestContext.Create();
        var storage = new FakeObjectStorage();
        var source = await SeedUploadedSourceAsync(context, storage, "%PDF-1.7 test"u8.ToArray());
        var statusEvents = new CapturingSourceUploadStatusChangedEventPublisher();
        var handler = CreateHandler(context, storage, scannerIsSafe: false, statusEvents: statusEvents);

        await handler.Handle(new VerifyUploadedSourceCommand
        {
            TenantId = context.SessionService.TenantId,
            SourceId = source.Id,
            StorageKey = source.StorageKey!
        }, CancellationToken.None);

        Assert.Equal(SourceUploadStatus.Quarantined, source.UploadStatus);
        Assert.Contains("/quarantine/", source.StorageKey, StringComparison.Ordinal);
        Assert.Equal(SourceStorageKey.ToLocator(source.StorageKey!), source.Locator);
        var statusEvent = Assert.Single(statusEvents.PublishedEvents);
        Assert.Equal(SourceUploadStatus.Quarantined, statusEvent.UploadStatus);
    }

    [Fact]
    public async Task StatusNotUploaded_IsIdempotent()
    {
        using var context = TestContext.Create();
        var storage = new FakeObjectStorage();
        var source = await SeedUploadedSourceAsync(context, storage, "%PDF-1.7 test"u8.ToArray(),
            SourceUploadStatus.Pending);
        var handler = CreateHandler(context, storage);

        await handler.Handle(new VerifyUploadedSourceCommand
        {
            TenantId = context.SessionService.TenantId,
            SourceId = source.Id,
            StorageKey = source.StorageKey!
        }, CancellationToken.None);

        Assert.Equal(SourceUploadStatus.Pending, source.UploadStatus);
        Assert.Empty(storage.DeletedKeys);
        Assert.Empty(storage.CopiedKeys);
    }

    [Fact]
    public async Task StaleDuplicateAfterVerified_DoesNotOverwriteVerifiedStatus()
    {
        using var context = TestContext.Create();
        var storage = new FakeObjectStorage();
        var content = "%PDF-1.7 test"u8.ToArray();
        var source = await SeedUploadedSourceAsync(context, storage, content);
        var stagingKey = source.StorageKey!;
        var verifiedKey = SourceStorageKey.ToVerifiedKey(stagingKey);
        var computedChecksum = BuildSha256(content);

        storage.Put(verifiedKey, content, "application/pdf");
        await context.DbContext.Sources
            .Where(item => item.TenantId == source.TenantId && item.Id == source.Id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.StorageKey, verifiedKey)
                .SetProperty(item => item.Locator, SourceStorageKey.ToLocator(verifiedKey))
                .SetProperty(item => item.Checksum, computedChecksum)
                .SetProperty(item => item.UploadStatus, SourceUploadStatus.Verified));
        await storage.DeleteAsync(stagingKey, CancellationToken.None);
        var handler = CreateHandler(context, storage);

        await handler.Handle(new VerifyUploadedSourceCommand
        {
            TenantId = context.SessionService.TenantId,
            SourceId = source.Id,
            StorageKey = stagingKey
        }, CancellationToken.None);

        await context.DbContext.Entry(source).ReloadAsync();
        Assert.Equal(SourceUploadStatus.Verified, source.UploadStatus);
        Assert.Equal(verifiedKey, source.StorageKey);
        Assert.Equal(SourceStorageKey.ToLocator(verifiedKey), source.Locator);
        Assert.Equal(computedChecksum, source.Checksum);
    }

    private static VerifyUploadedSourceCommandHandler CreateHandler(
        TestContext context,
        FakeObjectStorage storage,
        bool scannerIsSafe = true,
        CapturingSourceUploadStatusChangedEventPublisher? statusEvents = null)
    {
        return new VerifyUploadedSourceCommandHandler(
            context.DbContext,
            storage,
            new FakeThreatScanner(scannerIsSafe),
            Options.Create(new SourceUploadOptions()),
            statusEvents ?? new CapturingSourceUploadStatusChangedEventPublisher(),
            NullLogger<VerifyUploadedSourceCommandHandler>.Instance);
    }

    private static async Task<Common.Domain.Entities.Source> SeedUploadedSourceAsync(
        TestContext context,
        FakeObjectStorage storage,
        byte[] content,
        SourceUploadStatus uploadStatus = SourceUploadStatus.Uploaded)
    {
        var sourceId = Guid.NewGuid();
        var storageKey = SourceStorageKey.BuildStagingKey(context.SessionService.TenantId, sourceId, "manual.pdf");
        var source = new Common.Domain.Entities.Source
        {
            Id = sourceId,
            TenantId = context.SessionService.TenantId,
            Locator = SourceStorageKey.ToLocator(storageKey),
            StorageKey = storageKey,
            Label = "Manual",
            Language = "en-US",
            MediaType = "application/pdf",
            SizeBytes = content.LongLength,
            Checksum = SourceChecksum.FromLocator(storageKey),
            UploadStatus = uploadStatus,
            CreatedBy = "test",
            UpdatedBy = "test"
        };

        context.DbContext.Sources.Add(source);
        await context.DbContext.SaveChangesAsync();
        storage.Put(storageKey, content, "application/pdf");
        return source;
    }

    private static string BuildSha256(byte[] content)
    {
        return $"sha256:{Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant()}";
    }
}
