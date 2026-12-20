using Querify.Models.Common.Dtos;
using Querify.Models.QnA.Dtos.Answer;

namespace Querify.QnA.Portal.Business.Answer.Abstractions;

public interface IAnswerService
{
    Task<Guid> Create(AnswerCreateRequestDto dto, CancellationToken token);
    Task Delete(Guid id, CancellationToken token);
    Task<PagedResultDto<AnswerDto>> GetAll(AnswerGetAllRequestDto requestDto, CancellationToken token);
    Task<AnswerDto> GetById(Guid id, CancellationToken token);
    Task<Guid> UpdateText(Guid id, AnswerTextUpdateRequestDto dto, CancellationToken token);
    Task<Guid> Update(Guid id, AnswerUpdateRequestDto dto, CancellationToken token);
    Task<Guid> Activate(Guid id, CancellationToken token);
    Task<Guid> Archive(Guid id, CancellationToken token);
    Task<Guid> AddSource(AnswerSourceLinkCreateRequestDto dto, CancellationToken token);
    Task RemoveSource(Guid answerId, Guid sourceLinkId, CancellationToken token);
}
