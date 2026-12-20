using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Models.Integrations.Constants;
using Querify.Models.Integrations.Dtos.Mail;

namespace Querify.Integrations.Public.Business.Mail.Controllers;

// Pub/Sub supplies a signed Google identity. The mail service verifies it before opening a user session.
[AllowAnonymous]
[ApiController]
[Route(MailRoutes.Push)]
public sealed class MailPushController(IMailService service) : ControllerBase
{
    [HttpPost("{tenantId:guid}/{id:guid}")]
    [RequestSizeLimit(16384)]
    [Consumes("application/json")]
    [ProducesResponseType<bool>(StatusCodes.Status200OK)]
    public Task<bool> Receive([FromRoute] Guid tenantId, [FromRoute] Guid id,
        [FromBody] MailPushRequestDto request, CancellationToken ct) =>
        service.Receive(tenantId, id, request, Request.Headers.Authorization.ToString(), ct);
}
