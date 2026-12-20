namespace Querify.Models.Planning.Dtos.Activity;

public sealed record ActivityGetAllRequestDto
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 500;
    public int? Offset { get; init; }
    public string? Search { get; init; }
    public Guid? RecordId { get; init; }
    public Guid? InteractionId { get; init; }
    public string? Action { get; init; }
    public string? Source { get; init; }
    public bool ChangesOnly { get; init; }
    public string? Status { get; init; }
}
