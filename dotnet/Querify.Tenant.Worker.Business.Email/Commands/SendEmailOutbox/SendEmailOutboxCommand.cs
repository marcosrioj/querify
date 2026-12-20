using MediatR;

namespace Querify.Tenant.Worker.Business.Email.Commands.SendEmailOutbox;

public sealed record SendEmailOutboxCommand(Guid Id, Guid TenantUserId, Guid ProcessingToken) : IRequest;
