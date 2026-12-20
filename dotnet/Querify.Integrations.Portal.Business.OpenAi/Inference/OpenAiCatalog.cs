using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Integrations.Portal.Business.OpenAi.ChatGpt;
using Querify.Integrations.Portal.Business.OpenAi.Platform;
using Querify.Models.Integrations.Constants;
using Querify.Models.Integrations.Dtos.OpenAi;

namespace Querify.Integrations.Portal.Business.OpenAi.Inference;

// Both credentials use the public model endpoint. Each catalogue describes different capabilities.
internal sealed partial class OpenAiCatalog(HttpClient client)
{
    [GeneratedRegex(@"\A[A-Za-z0-9._:-]{1,100}\z")]
    internal static partial Regex Slug();

    public async Task<OpenAiModelDto[]> List(OpenAiConnection connection, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, OpenAiApi.Base + "/models");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", connection.Token);
        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, ct);
        }
        catch (Exception error)
            when (error is HttpRequestException
                || error is OperationCanceledException && !ct.IsCancellationRequested
            )
        {
            throw new ApiErrorException("openai_unavailable", 503);
        }
        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw OpenAiResponses.Failure(connection.Provider, response.StatusCode);
            }
            try
            {
                var root = JsonElement.Parse(
                    await response.Content.ReadAsByteArrayAsync(ct),
                    new JsonDocumentOptions { MaxDepth = 32, AllowDuplicateProperties = false }
                );
                return connection.Provider == OpenAiProviders.Platform
                    ? PlatformCatalog.Parse(root)
                    : ChatGptCatalog.Parse(root);
            }
            catch (Exception error)
                when (error is JsonException or InvalidOperationException or KeyNotFoundException)
            {
                throw new ApiErrorException("openai_unavailable", 503);
            }
        }
    }
}
