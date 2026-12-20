using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;
using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Integrations.Portal.Business.Mail.BusinessRules;
using Querify.Integrations.Portal.Business.Mail.Sync;
using Querify.Models.Integrations.Constants;
using Querify.Models.Integrations.Dtos.Connection;
using Querify.Models.Integrations.Dtos.Mail;

namespace Querify.Integrations.Portal.Business.Mail.Google;

internal sealed class GoogleMailCredentials(
    IntegrationVault vault, MailStore store, GoogleMail gmail, HttpClient http, IConfiguration config, TimeProvider clock)
    : IGoogleMailCredentials
{
    private const string Read = "https://www.googleapis.com/auth/gmail.readonly";
    private const string Send = "https://www.googleapis.com/auth/gmail.send";
    private const string Modify = "https://www.googleapis.com/auth/gmail.modify";
    internal const string GrantKey = "gmail";
    private const string AttemptKey = "gmail-oauth";
    private sealed record Attempt(string State, string Verifier, DateTimeOffset ExpiresUtc, string ClientId);
    private sealed record Grant(string Email, string AccessToken, string RefreshToken, DateTimeOffset ExpiresUtc,
        bool Modify, string ClientId);
    private GoogleClient? Client => vault.Read<GoogleClient>(GoogleClient.Key);
    private GoogleClient RequireClient() => Client ?? throw new ApiErrorException("google_unconfigured", 422);
    public string? ClientId => Client?.Id;
    // A pre-upgrade grant identifies the original client for the settings form, but cannot supply its secret.
    public string? GrantClientId => vault.Read<Grant>(GrantKey)?.ClientId;
    public string? RedirectUri => Uri.TryCreate(config["Integrations:PortalOrigin"], UriKind.Absolute, out var uri)
        && (uri.Scheme == "https" || uri is { IsLoopback: true, Scheme: "http" })
        && string.IsNullOrEmpty(uri.UserInfo) ? uri.GetLeftPart(UriPartial.Authority) + MailRoutes.PortalRedirect
        : null;
    private string Redirect => RedirectUri ?? throw new ApiErrorException("google_unconfigured", 503);

    private Grant? CurrentGrant() => ClientId is { } id && vault.Read<Grant>(GrantKey) is { } grant
        && grant.ClientId == id ? grant : null;
    public string? Account() => CurrentGrant()?.Email;
    public bool CanModify() => CurrentGrant()?.Modify == true;

    public bool Configure(GoogleSettingsRequestDto request)
    {
        var previous = Client;
        var client = GoogleClient.From(request, previous);
        var origin = MailStore.NormalizeOrigin(request.PushOrigin);
        var mail = store.Read();
        if (mail.StartingUntilUtc > clock.GetUtcNow())
            throw new ApiErrorException("mail_sync_busy", 409);

        // An existing installation may have a grant from before clients were saved per member.
        // Only the same OAuth client can resume that grant and its mailbox.
        var oldId = previous?.Id ?? GrantClientId;
        if (client != previous)
        {
            vault.Remove(AttemptKey);
            vault.Write(GoogleClient.Key, client);
        }
        if (oldId != null && oldId != client.Id)
        {
            vault.Remove(GrantKey);
            store.Reset(origin);
        }
        else if (vault.Id(MailStore.Key) == null || mail.PushOrigin != origin)
        {
            // Keep the cursor and subscription reservation until the owner confirms the new destination.
            store.Update(state => state with
            {
                PushOrigin = origin,
                ConfiguredEndpoint = null,
                LastPushUtc = null,
                VerificationRequestedUtc = null
            });
        }
        return true;
    }

    public string Begin()
    {
        var client = RequireClient();
        var redirect = Redirect;
        var state = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(48));
        vault.Write(AttemptKey, new Attempt(state, verifier, clock.GetUtcNow().AddMinutes(10), client.Id));
        return QueryHelpers.AddQueryString("https://accounts.google.com/o/oauth2/v2/auth",
            new Dictionary<string, string?>
            {
                ["client_id"] = client.Id, ["response_type"] = "code", ["redirect_uri"] = redirect,
                ["scope"] = $"{Read} {Send} {Modify}", ["access_type"] = "offline",
                ["prompt"] = "consent select_account", ["state"] = state, ["code_challenge_method"] = "S256",
                ["code_challenge"] = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))
            });
    }

    public async Task<bool> Complete(AuthorizationRequestDto request, CancellationToken ct)
    {
        var attempt = vault.Read<Attempt>(AttemptKey);
        if (attempt == null || attempt.ExpiresUtc <= clock.GetUtcNow() || request.Code is not { Length: > 0 and <= 4096 }
            || request.State != attempt.State || attempt.ClientId != ClientId)
            throw new ApiErrorException("google_invalid_state", 403);
        vault.Remove(AttemptKey);
        await vault.Commit(ct);
        var grant = await Exchange(new()
        {
            ["grant_type"] = "authorization_code", ["code"] = request.Code,
            ["code_verifier"] = attempt.Verifier, ["redirect_uri"] = Redirect
        }, null, ct);
        Bind(grant);
        return true;
    }

    public async Task<bool> Copy(Guid source, CancellationToken ct)
    {
        var grant = await vault.ReadSource<Grant>(source, GrantKey, ct);
        if (grant == null) throw new ApiErrorException("gmail_disconnected", 422);
        if (grant.ClientId != RequireClient().Id) throw new ApiErrorException("google_client_mismatch", 422);
        Bind(grant);
        vault.Remove(AttemptKey);
        return true;
    }

    private void Bind(Grant grant)
    {
        // Include the client's revision in the same commit as the grant. A slow first sign-in or
        // copy must fail if the owner removed or replaced the credentials while it was in flight.
        vault.Write(GoogleClient.Key, RequireClient());
        // Keep the preallocated URL on first sign-in. Never inherit another mailbox's route or cursor.
        if (Account() is { } email && !string.Equals(grant.Email, email, StringComparison.OrdinalIgnoreCase))
            store.Reset(store.Read().PushOrigin);
        vault.Write(GrantKey, grant);
    }

    public bool Disconnect(bool removeGoogle)
    {
        // Revoking a Google client grant or stopping its watch here could disable another tenant's copy.
        vault.Remove(AttemptKey);
        if (removeGoogle)
        {
            vault.Remove(GoogleClient.Key);
            vault.Remove(MailStore.Key);
        }
        else if (vault.Id(GrantKey) != null)
        {
            store.Reset(store.Read().PushOrigin);
        }
        vault.Remove(GrantKey);
        return true;
    }

    public async ValueTask<GoogleMailAccess?> GetAccess(CancellationToken ct)
    {
        if (CurrentGrant() is not { } grant) return null;
        if (grant.ExpiresUtc <= clock.GetUtcNow().AddMinutes(1))
        {
            grant = await Exchange(new()
            {
                ["grant_type"] = "refresh_token", ["refresh_token"] = grant.RefreshToken
            }, grant, ct);
            vault.Write(GrantKey, grant);
            await vault.Commit(ct);
        }
        return new GoogleMailAccess(grant.Email, grant.AccessToken, grant.Modify);
    }

    private async Task<Grant> Exchange(Dictionary<string, string> parameters, Grant? previous, CancellationToken ct)
    {
        var client = RequireClient();
        parameters["client_id"] = client.Id;
        parameters["client_secret"] = client.Secret;
        try
        {
            using var form = new FormUrlEncodedContent(parameters);
            using var response = await http.PostAsync("https://oauth2.googleapis.com/token", form, ct);
            if (!response.IsSuccessStatusCode)
                throw new ApiErrorException("google_reconnect", 422);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            var accessToken = json.GetProperty("access_token").GetString();
            var refreshToken = json.TryGetProperty("refresh_token", out var token) ? token.GetString() : previous?.RefreshToken;
            var seconds = json.GetProperty("expires_in").GetInt32();
            var scopes = json.TryGetProperty("scope", out var scope) ? scope.GetString()?.Split(' ') : null;
            if (accessToken is not { Length: > 0 and <= 16384 } || refreshToken is not { Length: > 0 and <= 16384 }
                || seconds is < 1 or > 86400 || (scopes == null ? previous == null :
                    !scopes.Contains(Read) || !scopes.Contains(Send)))
                throw new ApiErrorException("gmail_denied", 422);
            var email = previous?.Email ?? await gmail.Account(accessToken, ct);
            if (!MailRules.IsAddress(email)) throw new ApiErrorException("gmail_denied", 422);
            return new Grant(email, accessToken, refreshToken, clock.GetUtcNow().AddSeconds(seconds),
                scopes?.Contains(Modify) ?? previous!.Modify, client.Id);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException or FormatException
            or InvalidOperationException || e is OperationCanceledException && !ct.IsCancellationRequested)
        {
            throw new ApiErrorException("gmail_unavailable", 502);
        }
    }
}
