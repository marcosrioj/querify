using MediatR;

namespace Querify.QnA.Portal.Business.SourceGeneration.Commands.ExecuteSpaceGenerationRun;

public sealed class SourcesExecuteSpaceGenerationRunCommand : IRequest<Guid>
{
    public required Guid RunId { get; set; }
}
