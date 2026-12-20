using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Queries.GetMailMessage;

internal sealed record GetMailMessageQuery(string Id) : IRequest<MailMessageDto>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
