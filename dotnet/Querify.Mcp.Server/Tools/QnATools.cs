using System.ComponentModel;
using MediatR;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;
using Querify.Mcp.Common.Constants;
using Querify.Mcp.Common.Results;
using Querify.Mcp.Server.Infrastructure;
using Querify.Mcp.Server.Options;
using Querify.Models.QnA.Dtos.Answer;
using Querify.Models.QnA.Dtos.Question;
using Querify.Models.QnA.Dtos.Search;
using Querify.Models.QnA.Dtos.Source;
using Querify.Models.QnA.Dtos.SourceGeneration;
using Querify.Models.QnA.Dtos.Space;
using Querify.Models.QnA.Enums;
using Querify.QnA.Portal.Business.Answer.Commands.ActivateAnswer;
using Querify.QnA.Portal.Business.Answer.Commands.AddSource;
using Querify.QnA.Portal.Business.Answer.Commands.CreateAnswer;
using Querify.QnA.Portal.Business.Question.Commands.AddSource;
using Querify.QnA.Portal.Business.Question.Commands.CreateQuestion;
using Querify.QnA.Portal.Business.Question.Queries.GetQuestion;
using Querify.QnA.Portal.Business.Question.Queries.GetQuestionList;
using Querify.QnA.Portal.Business.Source.Commands.CreateSource;
using Querify.QnA.Portal.Business.SourceGeneration.Abstractions;
using Querify.QnA.Portal.Business.Source.Queries.GetSource;
using Querify.QnA.Portal.Business.Source.Queries.GetSourceList;
using Querify.QnA.Portal.Business.Space.Queries.GetSpace;
using Querify.QnA.Portal.Business.Space.Queries.GetSpaceList;
using Querify.QnA.Public.Business.Search.Queries.Search;
using QuerifyMcpServerOptions = Querify.Mcp.Server.Options.McpServerOptions;

namespace Querify.Mcp.Server.Tools;

[McpServerToolType]
public sealed class QnATools(
    IMediator mediator,
    ISourceGenerationService generation,
    IOptions<QuerifyMcpServerOptions> options)
{
    [McpServerTool(
        Name = McpToolNames.QnAListSpaces,
        ReadOnly = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Reads QnA spaces for a tenant through the QnA Space query boundary.")]
    public Task<string> ListSpaces(
        [Description("Optional text filter for space name, slug, summary, or language.")]
        string? searchText = null,
        [Description("Zero-based item offset.")]
        int skipCount = 0,
        [Description("Requested page size. The server caps this with McpServer:ToolResultMaxItems.")]
        int maxResultCount = 20,
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
            await mediator.Send(new SpacesGetSpaceListQuery
            {
                Request = new SpaceGetAllRequestDto
                {
                    SearchText = searchText,
                    SkipCount = NormalizeSkip(skipCount),
                    MaxResultCount = NormalizeTake(maxResultCount)
                }
            }, cancellationToken));
    }

    [McpServerTool(
        Name = McpToolNames.QnAGetSpace,
        ReadOnly = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Reads one QnA space by id through the QnA Space query boundary.")]
    public Task<string> GetSpace(
        [Description("Space id.")]
        Guid id,
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
            await mediator.Send(new SpacesGetSpaceQuery { Id = id }, cancellationToken));
    }

    [McpServerTool(
        Name = McpToolNames.QnAListQuestions,
        ReadOnly = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Reads QnA questions for a tenant through the QnA Question query boundary.")]
    public Task<string> ListQuestions(
        [Description("Optional space filter.")]
        Guid? spaceId = null,
        [Description("Optional source filter.")]
        Guid? sourceId = null,
        [Description("Optional text filter.")]
        string? searchText = null,
        [Description("Zero-based item offset.")]
        int skipCount = 0,
        [Description("Requested page size. The server caps this with McpServer:ToolResultMaxItems.")]
        int maxResultCount = 20,
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
            await mediator.Send(new QuestionsGetQuestionListQuery
            {
                Request = new QuestionGetAllRequestDto
                {
                    SpaceId = spaceId,
                    SourceId = sourceId,
                    SearchText = searchText,
                    SkipCount = NormalizeSkip(skipCount),
                    MaxResultCount = NormalizeTake(maxResultCount)
                }
            }, cancellationToken));
    }

    [McpServerTool(
        Name = McpToolNames.QnAGetQuestion,
        ReadOnly = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Reads one QnA question by id through the QnA Question query boundary.")]
    public Task<string> GetQuestion(
        [Description("Question id.")]
        Guid id,
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
            await mediator.Send(new QuestionsGetQuestionQuery { Id = id }, cancellationToken));
    }

    [McpServerTool(
        Name = McpToolNames.QnASearch,
        ReadOnly = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Searches tenant QnA content through the QnA Search query boundary. Supports question, answer, tag, and space text matching.")]
    public Task<string> Search(
        [Description("Optional search text matched against questions, answers, tags, and spaces.")]
        string? searchText = null,
        [Description("Optional space id filter.")]
        Guid? spaceId = null,
        [Description("Optional space slug filter.")]
        string? spaceSlug = null,
        [Description("Optional question status filter.")]
        QuestionStatus? status = null,
        [Description("Optional question visibility filter.")]
        VisibilityScope? visibility = null,
        [Description("Zero-based item offset.")]
        int skipCount = 0,
        [Description("Requested page size. The server caps this with McpServer:ToolResultMaxItems.")]
        int maxResultCount = 20,
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
            await mediator.Send(new QnASearchQuery
            {
                Request = new QnASearchGetAllRequestDto
                {
                    SearchText = searchText,
                    SpaceId = spaceId,
                    SpaceSlug = spaceSlug,
                    Status = status,
                    Visibility = visibility,
                    SkipCount = NormalizeSkip(skipCount),
                    MaxResultCount = NormalizeTake(maxResultCount)
                }
            }, cancellationToken));
    }

    [McpServerTool(
        Name = McpToolNames.QnAListSources,
        ReadOnly = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Reads QnA sources for a tenant through the QnA Source query boundary.")]
    public Task<string> ListSources(
        [Description("Optional text filter.")]
        string? searchText = null,
        [Description("Zero-based item offset.")]
        int skipCount = 0,
        [Description("Requested page size. The server caps this with McpServer:ToolResultMaxItems.")]
        int maxResultCount = 20,
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
            await mediator.Send(new SourcesGetSourceListQuery
            {
                Request = new SourceGetAllRequestDto
                {
                    SearchText = searchText,
                    SkipCount = NormalizeSkip(skipCount),
                    MaxResultCount = NormalizeTake(maxResultCount)
                }
            }, cancellationToken));
    }

    [McpServerTool(
        Name = McpToolNames.QnAGetSource,
        ReadOnly = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Reads one QnA source by id through the QnA Source query boundary.")]
    public Task<string> GetSource(
        [Description("Source id.")]
        Guid id,
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
            await mediator.Send(new SourcesGetSourceQuery { Id = id }, cancellationToken));
    }

    [McpServerTool(
        Name = McpToolNames.QnAGetSourceGenerationRun,
        ReadOnly = true,
        Destructive = false,
        OpenWorld = false)]
    [Description("Reads a QnA source generation run through the QnA SourceGeneration query boundary.")]
    public Task<string> GetSourceGenerationRun(
        [Description("Source generation run id.")]
        Guid runId,
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
            await generation.GetRun(runId, cancellationToken));
    }

    [McpServerTool(
        Name = McpToolNames.QnAGenerateSpaceFromSource,
        ReadOnly = false,
        Destructive = false,
        OpenWorld = false)]
    [Description("Starts automatic source-to-space draft generation through the QnA SourceGeneration command boundary. The command derives the space name, slug, language, graph size, evidence links, and citation policy. Returns a run id and requires write tools to be enabled.")]
    public Task<string> GenerateSpaceFromSource(
        [Description("Source id used to ground the generated space.")]
        Guid sourceId,
        [Description("Optional extraction goal or audience note.")]
        string? extractionGoal = null,
        [Description("Optional section or range hint for long sources.")]
        string? contentHint = null,
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
        {
            var runId = await generation.GenerateSpace(sourceId, new SourceGenerateSpaceRequestDto
            {
                ExtractionGoal = extractionGoal,
                ContentHint = contentHint
            }, cancellationToken);
            return new McpWriteResult(runId);
        });
    }

    [McpServerTool(
        Name = McpToolNames.QnACreateQuestion,
        ReadOnly = false,
        Destructive = false,
        OpenWorld = false)]
    [Description("Creates a Draft/Internal QnA question through the QnA Question command boundary. Requires write tools to be enabled. " +
        "Keep the title in plain text. Use short paragraphs in summary or contextNote when useful. " + ContentGuidance.NewText)]
    public Task<string> CreateQuestion(
        [Description("Space id that will own the question.")]
        Guid spaceId,
        [Description("Question title.")]
        string title,
        [Description("Optional short summary.")]
        string? summary = null,
        [Description("Optional operator note.")]
        string? contextNote = null,
        [Description("Sort order within the space or follow-up branch.")]
        int sort = 0,
        [Description("Parent answer id when creating a follow-up question.")]
        Guid? parentAnswerId = null,
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
        {
            var id = await mediator.Send(new QuestionsCreateQuestionCommand
            {
                Request = new QuestionCreateRequestDto
                {
                    SpaceId = spaceId,
                    Title = title,
                    Summary = summary,
                    ContextNote = contextNote,
                    Status = QuestionStatus.Draft,
                    Visibility = VisibilityScope.Internal,
                    OriginChannel = ChannelKind.Api,
                    Sort = sort,
                    ParentAnswerId = parentAnswerId
                }
            }, cancellationToken);

            return new McpWriteResult(id);
        });
    }

    [McpServerTool(
        Name = McpToolNames.QnACreateAnswer,
        ReadOnly = false,
        Destructive = false,
        OpenWorld = false)]
    [Description("Creates a Draft/Internal QnA answer through the QnA Answer command boundary. Requires write tools to be enabled. " +
        "Keep the headline in plain text. In body or contextNote, consider short explanations alongside machine-readable data. " +
        ContentGuidance.NewText)]
    public Task<string> CreateAnswer(
        [Description("Question id that will own the answer.")]
        Guid questionId,
        [Description("Answer headline.")]
        string headline,
        [Description("Optional answer body.")]
        string? body = null,
        [Description("Optional operator note.")]
        string? contextNote = null,
        [Description("Optional author label.")]
        string? authorLabel = null,
        [Description("Sort order within the parent question.")]
        int sort = 0,
        [Description("Optional follow-up question ids supported by this answer.")]
        IReadOnlyList<Guid>? followUpQuestionIds = null,
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
        {
            var id = await mediator.Send(new AnswersCreateAnswerCommand
            {
                Request = new AnswerCreateRequestDto
                {
                    QuestionId = questionId,
                    Headline = headline,
                    Body = body,
                    Kind = AnswerKind.Imported,
                    Status = AnswerStatus.Draft,
                    Visibility = VisibilityScope.Internal,
                    ContextNote = contextNote,
                    AuthorLabel = authorLabel,
                    Sort = sort,
                    FollowUpQuestionIds = followUpQuestionIds ?? []
                }
            }, cancellationToken);

            return new McpWriteResult(id);
        });
    }

    [McpServerTool(
        Name = McpToolNames.QnAActivateAnswer,
        ReadOnly = false,
        Destructive = false,
        OpenWorld = false)]
    [Description("Activates a QnA answer through the QnA Answer command boundary. Requires write tools to be enabled.")]
    public Task<string> ActivateAnswer(
        [Description("Answer id.")]
        Guid answerId,
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
        {
            var id = await mediator.Send(new AnswersActivateAnswerCommand { Id = answerId }, cancellationToken);
            return new McpWriteResult(id);
        });
    }

    [McpServerTool(
        Name = McpToolNames.QnACreateSource,
        ReadOnly = false,
        Destructive = false,
        OpenWorld = false)]
    [Description("Creates a QnA source through the QnA Source command boundary. Requires write tools to be enabled.")]
    public Task<string> CreateSource(
        [Description("Source locator, such as an HTTP URL or storage locator.")]
        string locator,
        [Description("Source language code.")]
        string language = "en",
        [Description("Optional source label.")]
        string? label = null,
        [Description("Optional operator note.")]
        string? contextNote = null,
        [Description("Optional external source id.")]
        string? externalId = null,
        [Description("Optional media type.")]
        string? mediaType = null,
        [Description("Optional metadata JSON.")]
        string? metadataJson = null,
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
        {
            var id = await mediator.Send(new SourcesCreateSourceCommand
            {
                Request = new SourceCreateRequestDto
                {
                    Locator = locator,
                    Label = label,
                    ContextNote = contextNote,
                    ExternalId = externalId,
                    Language = language,
                    MediaType = mediaType,
                    MetadataJson = metadataJson
                }
            }, cancellationToken);

            return new McpWriteResult(id);
        });
    }

    [McpServerTool(
        Name = McpToolNames.QnALinkQuestionSource,
        ReadOnly = false,
        Destructive = false,
        OpenWorld = false)]
    [Description("Links an existing source to a QnA question through the QnA Question command boundary. Requires write tools to be enabled.")]
    public Task<string> LinkQuestionSource(
        [Description("Question id.")]
        Guid questionId,
        [Description("Source id.")]
        Guid sourceId,
        [Description("Source role.")]
        SourceRole role = SourceRole.Evidence,
        [Description("Display order for the source link.")]
        int order = 0,
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
        {
            var id = await mediator.Send(new QuestionsAddSourceCommand
            {
                Request = new QuestionSourceLinkCreateRequestDto
                {
                    QuestionId = questionId,
                    SourceId = sourceId,
                    Role = role,
                    Order = order
                }
            }, cancellationToken);

            return new McpWriteResult(id);
        });
    }

    [McpServerTool(
        Name = McpToolNames.QnALinkAnswerSource,
        ReadOnly = false,
        Destructive = false,
        OpenWorld = false)]
    [Description("Links an existing source to a QnA answer through the QnA Answer command boundary. Requires write tools to be enabled.")]
    public Task<string> LinkAnswerSource(
        [Description("Answer id.")]
        Guid answerId,
        [Description("Source id.")]
        Guid sourceId,
        [Description("Source role.")]
        SourceRole role = SourceRole.Evidence,
        [Description("Display order for the source link.")]
        int order = 0,
        [Description(McpInvocation.DetailHint)] string? detail = null,
        CancellationToken cancellationToken = default)
    {
        return McpToolExecution.ExecuteAsync(async () =>
        {
            var id = await mediator.Send(new AnswersAddSourceCommand
            {
                Request = new AnswerSourceLinkCreateRequestDto
                {
                    AnswerId = answerId,
                    SourceId = sourceId,
                    Role = role,
                    Order = order
                }
            }, cancellationToken);

            return new McpWriteResult(id);
        });
    }

    private static int NormalizeSkip(int skipCount)
    {
        return Math.Max(0, skipCount);
    }

    private int NormalizeTake(int maxResultCount)
    {
        var configuredLimit = options.Value.ToolResultMaxItems <= 0 ? 20 : options.Value.ToolResultMaxItems;
        var requested = maxResultCount <= 0 ? configuredLimit : maxResultCount;
        return Math.Clamp(requested, 1, configuredLimit);
    }
}
