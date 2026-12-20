using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Querify.Integrations.Portal.Business.OpenAi.Storage;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Integrations.Dtos.OpenAi;

namespace Querify.Integrations.Portal.Business.OpenAi.Platform;

// An OpenAI Platform API key billed to the owner's API account. Only its last four characters are shown.
internal sealed partial class PlatformAccount(IntegrationVault store, TimeProvider clock)
{
    [GeneratedRegex(@"\Ask-[A-Za-z0-9_-]{20,300}\z")]
    private static partial Regex Shape();

    public static bool Valid([NotNullWhen(true)] string? key) => key != null && Shape().IsMatch(key);

    public PlatformStatusDto Status()
    {
        PlatformProfile? profile;
        try
        {
            profile = store.Read<PlatformProfile>(PlatformProfile.StorageKey);
        }
        catch (ApiErrorException)
        {
            // An unreadable key file must not prevent opening Settings.
            return new PlatformStatusDto(false, null, null, null, null);
        }
        var connected = Valid(profile?.Key);
        return new PlatformStatusDto(
            connected,
            connected ? profile!.Key![^4..] : null,
            profile?.Model,
            profile?.Effort,
            connected ? profile!.SavedUtc : null
        );
    }

    private PlatformProfile? Current() => store.Read<PlatformProfile>(PlatformProfile.StorageKey);

    public PlatformProfile Profile() =>
        Current() is { } profile && Valid(profile.Key)
            ? profile
            : throw new ApiErrorException("openai_key_required", 422);

    public void Save(PlatformProfile profile) => store.Write(PlatformProfile.StorageKey, profile);

    public void SaveKey(string key) =>
        Save((Current() ?? new PlatformProfile()) with { Key = key, SavedUtc = clock.GetUtcNow() });

    public async Task Copy(Guid source, CancellationToken ct)
    {
        var key = (await store.ReadSource<PlatformProfile>(source, PlatformProfile.StorageKey, ct))?.Key;
        if (!Valid(key)) throw new ApiErrorException("openai_key_required", 422);
        SaveKey(key);
    }

    // Keep the chosen model so a replacement key can be used without choosing it again.
    public bool Remove()
    {
        if (Current() is not { Key: not null } profile)
        {
            return true;
        }
        Save(profile with { Key = null, SavedUtc = null });
        return true;
    }
}
