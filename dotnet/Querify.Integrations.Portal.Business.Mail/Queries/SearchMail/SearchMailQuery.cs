using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Queries.SearchMail;

internal sealed record SearchMailQuery(MailSearchRequestDto Request) : IRequest<MailSearchPageDto>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
