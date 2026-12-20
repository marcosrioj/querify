using MediatR;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;
using Querify.Models.Integrations.Dtos.Mail;

namespace Querify.Integrations.Portal.Business.Mail.Commands.ConfigureGoogle;

internal sealed record ConfigureGoogleCommand(GoogleSettingsRequestDto Request) : IRequest<bool>, IIntegrationRequest;
