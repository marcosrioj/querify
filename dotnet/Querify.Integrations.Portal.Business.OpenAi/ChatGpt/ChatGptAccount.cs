using System.Net;
using Querify.Models.Integrations.Dtos.Connection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Querify.Integrations.Portal.Business.OpenAi.Inference;
using Querify.Integrations.Portal.Business.OpenAi.Storage;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Integrations.Dtos.OpenAi;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using static Querify.Integrations.Portal.Business.OpenAi.Inference.OpenAiApi;

namespace Querify.Integrations.Portal.Business.OpenAi.ChatGpt;

// Sign in with ChatGPT for a local app: dynamic registration, PKCE, a loopback callback and
// rotating refresh tokens. Only one attempt is active. Tokens never leave the host.
internal sealed class ChatGptAccount(
    IntegrationVault store,
    TimeProvider clock,
    HttpClient http,
    ChatGptCallback callback
) : IDisposable
{
    internal const string Issuer = "https://auth.openai.com";
    internal const string AuthorizeUrl = Issuer + "/api/accounts/authorize";
    internal const string TokenUrl = Issuer + "/api/accounts/oauth/token";
    internal const string Resource = OpenAiApi.Base;
    internal const string Dynamic = "dynamic_agent_client";
    internal const string PlanScope = "chatgpt.tokens.use.direct";

    private const string Scopes = "openid profile email offline_access resource.invoke " + PlanScope;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(30);
    private static readonly string[] Terminal =
    [
        "invalid_grant",
        "invalid_refresh_token",
        "token_expired",
        "refresh_token_expired",
        "refresh_token_invalidated",
        "refresh_token_reused",
    ];
    private static readonly JsonDocumentOptions Strict = new()
    {
        MaxDepth = 16,
        AllowDuplicateProperties = false,
    };

    private static readonly SemaphoreSlim Renewal = new(1, 1);
    private readonly SemaphoreSlim discovery = new(1, 1);
    private IList<SecurityKey>? keys;
    private DateTimeOffset keysExpire;
    private const string PendingKey = "chatgpt-oauth";

    private sealed record Attempt(Guid HostId, string Client, string State, string Nonce, string Verifier,
        DateTimeOffset ExpiresUtc);

    private sealed record Tokens(
        string Access,
        DateTimeOffset AccessExpires,
        string? Refresh,
        DateTimeOffset? Earliest,
        string[] Scopes,
        string? IdToken
    );

    public bool Available => callback.Available;

    private ChatGptProfile? Current()
    {
        if (!Available || store.Read<ChatGptProfile>(ChatGptProfile.StorageKey) is not { } choice)
            return null;
        var grant = store.Grant<ChatGptProfile>(choice.HostId);
        return grant == null ? null : grant with { Model = choice.Model, Effort = choice.Effort };
    }

    public ChatGptStatusDto Status()
    {
        try
        {
            var now = clock.GetUtcNow();
            var profile = Current();
            var pending = Available && store.Read<Attempt>(PendingKey)?.ExpiresUtc > now;
            var connected = profile?.Connected(now) == true;
            return new ChatGptStatusDto(connected, connected && profile!.PlanEnabled,
                connected ? profile!.Email : null, profile?.Model, profile?.Effort,
                pending ? "pending" : "idle", null, connected ? profile!.RefreshExpiresUtc : null,
                Linked: profile != null);
        }
        catch (ApiErrorException error) when (error.Message == "integration_storage_unavailable")
        {
            return new ChatGptStatusDto(false, false, null, null, null, "failed", "storage", null);
        }
    }

    public string Begin()
    {
        if (!Available) throw new ApiErrorException("chatgpt_unavailable", 503);
        var profile = Current();
        var attempt = new Attempt(profile?.HostId ?? Guid.NewGuid(), profile?.ClientId ?? Dynamic,
            RandomToken(), RandomToken(), RandomToken(), clock.GetUtcNow().Add(Lifetime));
        callback.Begin(attempt.State, Lifetime);
        store.Write(PendingKey, attempt);

        var query = new Dictionary<string, string?>
        {
            ["client_id"] = attempt.Client,
            ["response_type"] = "code",
            ["redirect_uri"] = callback.Redirect,
            ["scope"] = Scopes,
            ["resource"] = Resource,
            ["state"] = attempt.State,
            ["nonce"] = attempt.Nonce,
            ["code_challenge_method"] = "S256",
            ["code_challenge"] = Base64UrlEncoder.Encode(
                SHA256.HashData(Encoding.ASCII.GetBytes(attempt.Verifier))
            ),
            ["ext_agent_host_id"] = $"urn:uuid:{attempt.HostId:D}",
        };
        if (attempt.Client == Dynamic)
        {
            query["agent_name_hint"] = "Querify";
        }
        return QueryHelpers.AddQueryString(AuthorizeUrl, query);
    }

    public async Task<string> AccessToken(CancellationToken ct)
    {
        await Renewal.WaitAsync(ct);
        try
        {
            var now = clock.GetUtcNow();
            var profile = Profile();
            if (profile.AccessToken != null && profile.AccessExpiresUtc > now.AddMinutes(1))
            {
                return profile.AccessToken;
            }
            if (profile.EarliestRefreshUtc > now)
            {
                return profile.AccessToken != null && profile.AccessExpiresUtc > now.AddSeconds(1)
                    ? profile.AccessToken
                    : throw new ApiErrorException("chatgpt_busy", 503);
            }

            await store.LinkGrant(profile.HostId, ct);
            profile = Profile();
            if (profile.AccessToken != null && profile.AccessExpiresUtc > now.AddMinutes(1))
                return profile.AccessToken;
            var renewed = await Refresh(profile, ct);
            store.SaveGrant(profile.HostId, renewed);
            await store.Commit(ct);
            return renewed.PlanEnabled
                ? renewed.AccessToken!
                : throw new ApiErrorException("chatgpt_plan_disabled", 422);
        }
        finally
        {
            Renewal.Release();
        }
    }

    // Revoke the refresh token when possible. Local tokens are removed either way.
    public async Task<bool> Disconnect(CancellationToken ct)
    {
        store.Remove(PendingKey);
        await Renewal.WaitAsync(ct);
        try
        {
            var profile = Current();
            if (profile == null) return true;
            store.Remove(ChatGptProfile.StorageKey);
            if (!await store.UnlinkGrant(profile.HostId, ct) || profile.RefreshToken == null) return true;
            var revoked = false;
            try
            {
                var endpoint = await Discover("revocation_endpoint", ct);
                using var form = new FormUrlEncodedContent(
                    new Dictionary<string, string>
                    {
                        ["token"] = profile.RefreshToken,
                        ["token_type_hint"] = "refresh_token",
                        ["client_id"] = profile.ClientId!,
                    }
                );
                using var response = await http.PostAsync(endpoint, form, ct);
                revoked = response.StatusCode == HttpStatusCode.OK;
            }
            catch (Exception error) when (error is HttpRequestException or ApiErrorException or JsonException)
            {
                // Removing local access still stops Querify from using the plan.
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // A provider timeout must not keep a credential the owner asked to remove.
            }
            return revoked;
        }
        finally
        {
            Renewal.Release();
        }
    }

    public ChatGptProfile Profile()
    {
        if (!Available) throw new ApiErrorException("chatgpt_unavailable", 503);
        var profile = Current();
        if (profile?.Connected(clock.GetUtcNow()) != true)
            throw new ApiErrorException("chatgpt_disconnected", 422);
        if (!profile.PlanEnabled) throw new ApiErrorException("chatgpt_plan_disabled", 422);
        return profile;
    }

    public void Save(ChatGptProfile profile) =>
        store.Write(ChatGptProfile.StorageKey, new ChatGptProfile
        {
            HostId = profile.HostId, Model = profile.Model, Effort = profile.Effort
        }, profile.HostId);

    public async Task Copy(Guid source, CancellationToken ct)
    {
        if (!Available) throw new ApiErrorException("chatgpt_unavailable", 503);
        var choice = await store.ReadSource<ChatGptProfile>(source, ChatGptProfile.StorageKey, ct)
            ?? throw new ApiErrorException("chatgpt_disconnected", 422);
        var current = Current();
        if (current != null && current.HostId != choice.HostId)
            throw new ApiErrorException("chatgpt_disconnect_first", 409);
        await store.LinkGrant(choice.HostId, ct);
        if (store.Grant<ChatGptProfile>(choice.HostId)?.Connected(clock.GetUtcNow()) != true)
            throw new ApiErrorException("chatgpt_disconnected", 422);
        Save(choice with { Model = current?.Model, Effort = current?.Effort });
        store.Remove(PendingKey);
    }

    public async Task<bool> Complete(AuthorizationRequestDto request, CancellationToken ct)
    {
        var attempt = store.Read<Attempt>(PendingKey);
        if (!Available || attempt == null || request.State != attempt.State ||
            attempt.ExpiresUtc <= clock.GetUtcNow())
            throw new ApiErrorException("chatgpt_invalid_state", 403);
        store.Remove(PendingKey);
        await store.Commit(ct);
        var client = request.ClientId ?? attempt.Client;
        var code = request.Code;
        if (
            client is not { Length: > 0 and <= 512 }
            || client == Dynamic
            || client.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_' or '.'))
            || attempt.Client != Dynamic && client != attempt.Client
            || code is not { Length: > 0 and <= 4096 }
        )
        {
            throw new ApiErrorException("chatgpt_invalid_grant", 422);
        }

        using var form = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["client_id"] = client,
                ["code"] = code,
                ["code_verifier"] = attempt.Verifier,
                ["redirect_uri"] = callback.Redirect,
                ["resource"] = Resource,
            }
        );
        using var response = await http.PostAsync(TokenUrl, form, ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new ApiErrorException("chatgpt_invalid_grant", 422);
        }
        var tokens = ReadTokens(await ReadJson(response, ct), requireRefresh: true);
        var identity = await Verify(
            tokens.IdToken ?? throw new ApiErrorException("chatgpt_invalid_identity", 422),
            client,
            attempt.Nonce,
            ct
        );
        var now = clock.GetUtcNow();
        var previous = Current();
        if (previous != null && (attempt.HostId != previous.HostId || previous.Subject != identity.Subject))
            throw new ApiErrorException("chatgpt_invalid_identity", 403);

        var profile = new ChatGptProfile
        {
            HostId = attempt.HostId, ClientId = client, Subject = identity.Subject, Email = identity.Email,
            Scopes = tokens.Scopes, AccessToken = tokens.Access, AccessExpiresUtc = tokens.AccessExpires,
            RefreshToken = tokens.Refresh, RefreshExpiresUtc = now.Add(RefreshLifetime),
            EarliestRefreshUtc = tokens.Earliest, Model = previous?.Model, Effort = previous?.Effort
        };
        store.SaveGrant(profile.HostId, profile);
        Save(profile);
        return true;
    }

    private async Task<ChatGptProfile> Refresh(ChatGptProfile profile, CancellationToken ct)
    {
        HttpResponseMessage response;
        try
        {
            using var form = new FormUrlEncodedContent(
                new Dictionary<string, string>
                {
                    ["grant_type"] = "refresh_token",
                    ["client_id"] = profile.ClientId!,
                    ["refresh_token"] = profile.RefreshToken!,
                    ["resource"] = Resource,
                }
            );
            response = await http.PostAsync(TokenUrl, form, ct);
        }
        catch (Exception error)
            when (error is HttpRequestException
                || error is OperationCanceledException && !ct.IsCancellationRequested
            )
        {
            // Keep the saved connection after a temporary network failure.
            throw new ApiErrorException("chatgpt_unavailable", 503);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var code = await ErrorCode(response, ct);
                if (Terminal.Contains(code))
                {
                    store.SaveGrant(profile.HostId, profile.WithoutTokens());
                    await store.Commit(ct);
                    throw new ApiErrorException("chatgpt_reconnect", 503);
                }
                throw code == "invalid_client"
                    ? new ApiErrorException("chatgpt_reconnect", 503)
                    : new ApiErrorException("chatgpt_unavailable", 503);
            }

            Tokens tokens;
            try
            {
                tokens = ReadTokens(await ReadJson(response, ct), requireRefresh: false);
            }
            catch (JsonException)
            {
                throw new ApiErrorException("chatgpt_unavailable", 503);
            }
            if (tokens.IdToken != null)
            {
                var identity = await Verify(tokens.IdToken, profile.ClientId!, null, ct);
                if (identity.Subject != profile.Subject)
                {
                    store.SaveGrant(profile.HostId, profile.WithoutTokens());
                    await store.Commit(ct);
                    throw new ApiErrorException("chatgpt_reconnect", 503);
                }
            }
            var now = clock.GetUtcNow();
            return profile with
            {
                Scopes = tokens.Scopes.Length == 0 ? profile.Scopes : tokens.Scopes,
                AccessToken = tokens.Access,
                AccessExpiresUtc = tokens.AccessExpires,
                RefreshToken = tokens.Refresh ?? profile.RefreshToken,
                RefreshExpiresUtc =
                    tokens.Refresh == null ? profile.RefreshExpiresUtc : now.Add(RefreshLifetime),
                EarliestRefreshUtc = tokens.Earliest,
            };
        }
    }

    private Tokens ReadTokens(JsonElement data, bool requireRefresh)
    {
        var now = clock.GetUtcNow();
        var access = Text(data, "access_token");
        var refresh = Text(data, "refresh_token");
        var scope = Text(data, "scope");
        if (
            access is not { Length: > 0 and <= 16384 }
            || !string.Equals(Text(data, "token_type"), "Bearer", StringComparison.OrdinalIgnoreCase)
            || !data.TryGetProperty("expires_in", out var seconds)
            || seconds.ValueKind != JsonValueKind.Number
            || !seconds.TryGetInt32(out var lifetime)
            || lifetime is < 1 or > 86400
            || refresh is { Length: 0 or > 16384 }
            || requireRefresh && refresh == null
        )
        {
            throw new ApiErrorException("chatgpt_invalid_grant", 422);
        }
        DateTimeOffset? earliest = null;
        if (data.TryGetProperty("earliest_refresh_at", out var at))
        {
            if (at.ValueKind == JsonValueKind.Number && at.TryGetInt64(out var epoch) && epoch > 0)
            {
                earliest =
                    epoch > 1_000_000_000_000
                        ? DateTimeOffset.FromUnixTimeMilliseconds(epoch)
                        : DateTimeOffset.FromUnixTimeSeconds(epoch);
            }
            else if (
                at.ValueKind == JsonValueKind.String
                && DateTimeOffset.TryParse(at.GetString(), out var parsed)
            )
            {
                earliest = parsed.ToUniversalTime();
            }
            // Never wait more than one access lifetime for a renewal window.
            if (earliest > now.AddSeconds(lifetime))
            {
                earliest = now.AddSeconds(lifetime);
            }
        }
        return new Tokens(
            access,
            now.AddSeconds(lifetime),
            refresh,
            earliest,
            scope?.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? [],
            Text(data, "id_token")
        );
    }

    private async Task<(string Subject, string? Email)> Verify(
        string token,
        string client,
        string? nonce,
        CancellationToken ct
    )
    {
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(
            token,
            new TokenValidationParameters
            {
                IssuerSigningKeys = await SigningKeys(ct),
                ValidateIssuerSigningKey = true,
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                ValidIssuer = Issuer,
                ValidAudience = client,
                IgnoreTrailingSlashWhenValidatingAudience = false,
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                RequireSignedTokens = true,
                RequireExpirationTime = true,
                LifetimeValidator = (notBefore, expires, _, _) =>
                    expires > clock.GetUtcNow().UtcDateTime.AddSeconds(-30)
                    && (notBefore == null || notBefore < clock.GetUtcNow().UtcDateTime.AddSeconds(30)),
            }
        );
        if (
            !result.IsValid
            || result.SecurityToken is not JsonWebToken jwt
            || jwt.Subject is not { Length: > 0 and <= 512 }
            || !jwt.Audiences.SequenceEqual([client])
            || jwt.TryGetPayloadValue<string>("azp", out var azp) && azp != client
            || nonce != null && (!jwt.TryGetPayloadValue<string>("nonce", out var actual) || actual != nonce)
        )
        {
            throw new ApiErrorException("chatgpt_invalid_identity", 422);
        }
        var email =
            jwt.TryGetPayloadValue<string>("email", out var address) && address is { Length: > 3 and <= 320 }
                ? address
                : null;
        return (jwt.Subject, email);
    }

    private async Task<IList<SecurityKey>> SigningKeys(CancellationToken ct)
    {
        await discovery.WaitAsync(ct);
        try
        {
            if (keys != null && keysExpire > clock.GetUtcNow())
            {
                return keys;
            }
        }
        finally
        {
            discovery.Release();
        }
        var location = await Discover("jwks_uri", ct);
        using var response = await http.GetAsync(location, ct);
        response.EnsureSuccessStatusCode();
        var set = new JsonWebKeySet(await response.Content.ReadAsStringAsync(ct)).GetSigningKeys();
        await discovery.WaitAsync(ct);
        try
        {
            keys = set;
            keysExpire = clock.GetUtcNow().AddMinutes(10);
            return set;
        }
        finally
        {
            discovery.Release();
        }
    }

    // Trust only HTTPS endpoints that the fixed issuer publishes on its own host.
    private async Task<Uri> Discover(string key, CancellationToken ct)
    {
        using var response = await http.GetAsync(Issuer + "/.well-known/openid-configuration", ct);
        response.EnsureSuccessStatusCode();
        var config = await ReadJson(response, ct);
        if (
            Text(config, "issuer") != Issuer
            || !Uri.TryCreate(Text(config, key), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !uri.IsDefaultPort
            || uri.IdnHost != "auth.openai.com"
            || uri.UserInfo.Length != 0
            || uri.Fragment.Length != 0
        )
        {
            throw new ApiErrorException("chatgpt_invalid_identity", 422);
        }
        return uri;
    }

    private static async Task<JsonElement> ReadJson(HttpResponseMessage response, CancellationToken ct)
    {
        if (
            response.Content.Headers.ContentType?.MediaType
            is not ("application/json" or "application/jwk-set+json")
        )
        {
            throw new JsonException("Unexpected content type.");
        }
        return JsonElement.Parse(await response.Content.ReadAsByteArrayAsync(ct), Strict);
    }

    private static async Task<string?> ErrorCode(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var data = await ReadJson(response, ct);
            if (!data.TryGetProperty("error", out var error))
            {
                return null;
            }
            return error.ValueKind switch
            {
                JsonValueKind.String => error.GetString(),
                JsonValueKind.Object => Text(error, "code"),
                _ => null,
            };
        }
        catch (Exception error) when (error is JsonException or HttpRequestException)
        {
            return null;
        }
    }

    private static string RandomToken() => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));

    public void Dispose()
    {
        discovery.Dispose();
        http.Dispose();
    }
}
