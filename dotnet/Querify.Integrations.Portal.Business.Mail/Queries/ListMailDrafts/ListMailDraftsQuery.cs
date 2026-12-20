using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Queries.ListMailDrafts;

internal sealed record ListMailDraftsQuery(MailDraftSearchRequestDto Request) : IRequest<MailDraftPageDto>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
