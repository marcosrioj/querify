using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Queries.GetMailStatus;

internal sealed record GetMailStatusQuery : IRequest<MailStatusDto>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
