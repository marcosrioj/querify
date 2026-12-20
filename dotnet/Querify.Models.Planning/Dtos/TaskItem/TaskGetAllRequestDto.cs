namespace Querify.Models.Planning.Dtos.TaskItem;

public sealed record TaskGetAllRequestDto
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 500;
    public int? Offset { get; init; }
    public string? Search { get; init; }
    public string? ListId { get; init; }
    public bool? Completed { get; init; }
    public string? Period { get; init; }
    public string? Sort { get; init; }
    public DateOnly? Today { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public Guid? ParentId { get; init; }
    public Guid? SeriesId { get; init; }
}
