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
using Querify.Models.Integrations.Dtos.Connection;

namespace Querify.Integrations.Portal.Business.Mail.Google;

internal sealed class GoogleMailCredentials(
    IntegrationVault vault, GoogleMail gmail, HttpClient http, IConfiguration config, TimeProvider clock)
    : IGoogleMailCredentials
{
    private const string Read = "https://www.googleapis.com/auth/gmail.readonly";
    private const string Send = "https://www.googleapis.com/auth/gmail.send";
    private const string Modify = "https://www.googleapis.com/auth/gmail.modify";
    internal const string GrantKey = "gmail";
    private const string AttemptKey = "gmail-oauth";
    private sealed record Attempt(string State, string Verifier, DateTimeOffset ExpiresUtc);
    private sealed record Grant(string Email, string AccessToken, string RefreshToken, DateTimeOffset ExpiresUtc,
        bool Modify, string ClientId);
    private string ClientId => config["Integrations:Google:ClientId"] is { Length: > 0 } id ? id
        : throw new ApiErrorException("google_unconfigured", 503);
    private string ClientSecret => config["Integrations:Google:ClientSecret"] is { Length: > 0 } secret ? secret
        : throw new ApiErrorException("google_unconfigured", 503);
    private string Redirect => Uri.TryCreate(config["Integrations:PortalOrigin"], UriKind.Absolute, out var uri)
        && (uri.Scheme == "https" || uri is { IsLoopback: true, Scheme: "http" })
        && string.IsNullOrEmpty(uri.UserInfo) ? uri.GetLeftPart(UriPartial.Authority) + "/app/integrations/gmail"
        : throw new ApiErrorException("google_unconfigured", 503);

    public string? Account() => vault.Read<Grant>(GrantKey)?.Email;
    public bool CanModify() => vault.Read<Grant>(GrantKey)?.Modify == true;

    public string Begin()
    {
        _ = ClientSecret;
        var state = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(48));
        vault.Write(AttemptKey, new Attempt(state, verifier, clock.GetUtcNow().AddMinutes(10)));
        return QueryHelpers.AddQueryString("https://accounts.google.com/o/oauth2/v2/auth",
            new Dictionary<string, string?>
            {
                ["client_id"] = ClientId, ["response_type"] = "code", ["redirect_uri"] = Redirect,
                ["scope"] = $"{Read} {Send} {Modify}", ["access_type"] = "offline",
                ["prompt"] = "consent select_account", ["state"] = state, ["code_challenge_method"] = "S256",
                ["code_challenge"] = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))
            });
    }

    public async Task<bool> Complete(AuthorizationRequestDto request, CancellationToken ct)
    {
        var attempt = vault.Read<Attempt>(AttemptKey);
        if (attempt == null || attempt.ExpiresUtc <= clock.GetUtcNow() || request.Code is not { Length: > 0 and <= 4096 }
            || request.State != attempt.State)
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
        if (grant == null || grant.ClientId != ClientId) throw new ApiErrorException("gmail_disconnected", 422);
        Bind(grant);
        vault.Remove(AttemptKey);
        return true;
    }

    private void Bind(Grant grant)
    {
        // A copied grant never brings a watch, inbox cursor or classification preferences with it.
        if (!string.Equals(grant.Email, Account(), StringComparison.OrdinalIgnoreCase))
            vault.Remove(MailStore.Key);
        if (vault.Id(MailStore.Key) == null)
            vault.Write(MailStore.Key, new MailState());
        vault.Write(GrantKey, grant);
    }

    public bool Disconnect()
    {
        // Revoking a Google client grant or stopping its watch here could disable another tenant's copy.
        vault.Remove(AttemptKey);
        vault.Remove(GrantKey);
        vault.Remove(MailStore.Key);
        return true;
    }

    public async ValueTask<GoogleMailAccess?> GetAccess(CancellationToken ct)
    {
        if (vault.Read<Grant>(GrantKey) is not { } grant || grant.ClientId != ClientId) return null;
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
        parameters["client_id"] = ClientId;
        parameters["client_secret"] = ClientSecret;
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
                scopes?.Contains(Modify) ?? previous!.Modify, ClientId);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException or FormatException
            or InvalidOperationException || e is OperationCanceledException && !ct.IsCancellationRequested)
        {
            throw new ApiErrorException("gmail_unavailable", 502);
        }
    }
}
