using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Commands.UpdateMailLabel;

internal sealed record UpdateMailLabelCommand(string Id, MailLabelUpdateRequestDto Request) : IRequest<bool>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
