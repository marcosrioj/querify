using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Queries.ListMailLabels;

internal sealed record ListMailLabelsQuery : IRequest<MailLabelDto[]>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
