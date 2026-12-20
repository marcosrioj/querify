using Querify.Common.Infrastructure.Core.Middleware;
using Querify.Models.Integrations.Dtos.Connection;
using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Models.Integrations.Constants;
using Querify.Integrations.Portal.Business.Mail.Sync;
using Querify.Models.Integrations.Dtos.Mail;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Querify.Integrations.Portal.Business.Mail.Controllers;

[Microsoft.AspNetCore.Authorization.Authorize]
[ApiController]
[WorkspaceRequired]
[Route(MailStore.BaseRoute)]
public sealed class MailController(IMailService service) : ControllerBase
{
    [HttpGet]
    public Task<MailStatusDto> Status(CancellationToken ct) => service.Status(ct);

    [HttpPost("messages")]
    [RequestSizeLimit(MailLimits.MaxRequestBytes)]
    [Produces("application/json")]
    [ProducesResponseType<string>(StatusCodes.Status200OK)]
    public async Task<JsonResult> Send([FromBody] MailSendRequestDto request, CancellationToken ct) =>
        new(await service.SendMessage(request, ct));

    [HttpPut("settings")]
    [ProducesResponseType<bool>(StatusCodes.Status200OK)]
    public Task<bool> Configure([FromBody] MailSettingsRequestDto request, CancellationToken ct) =>
        service.Configure(request, ct);

    [HttpPost("watch")]
    [ProducesResponseType<bool>(StatusCodes.Status200OK)]
    public Task<bool> Watch(CancellationToken ct) => service.Watch(ct);

    [HttpDelete("watch")]
    [ProducesResponseType<bool>(StatusCodes.Status200OK)]
    public Task<bool> StopWatch(CancellationToken ct) => service.StopWatch(ct);

    // The service verifies the Pub/Sub OIDC token.
    [Microsoft.AspNetCore.Authorization.AllowAnonymous]
    [HttpPost(MailStore.PushRoute)]
    [RequestSizeLimit(16384)]
    [ProducesResponseType<bool>(StatusCodes.Status200OK)]
    public Task<bool> Receive([FromRoute(Name = "tenantId")] Guid workspaceId, Guid id,
        [FromBody] MailPushRequestDto request, CancellationToken ct) =>
        service.Receive(workspaceId, id, request, Request.Headers.Authorization.ToString(), ct);

    [HttpPost("connect")]
    [ProducesResponseType<string>(StatusCodes.Status200OK)]
    public async Task<JsonResult> ConnectGmail(CancellationToken ct) =>
        new(await service.ConnectGmail(ct));

    [HttpPost("callback")]
    [ProducesResponseType<bool>(StatusCodes.Status200OK)]
    public Task<bool> CompleteGmail([FromBody] AuthorizationRequestDto request, CancellationToken ct) =>
        service.CompleteGmail(request, ct);

    [HttpPut("copy")]
    [ProducesResponseType<bool>(StatusCodes.Status200OK)]
    public Task<bool> CopyGmail([FromBody] CopyRequestDto request, CancellationToken ct) =>
        service.CopyGmail(request, ct);

    [HttpDelete]
    [ProducesResponseType<bool>(StatusCodes.Status200OK)]
    public Task<bool> DisconnectGmail(CancellationToken ct) =>
        service.DisconnectGmail(ct);
}
