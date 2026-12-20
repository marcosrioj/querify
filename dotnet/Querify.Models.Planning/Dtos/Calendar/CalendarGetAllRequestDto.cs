namespace Querify.Models.Planning.Dtos.Calendar;

public sealed record CalendarGetAllRequestDto
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 500;
    public int? Offset { get; init; }
    public string? Search { get; init; }
    public DateOnly? From { get; init; }
    public int Days { get; init; } = 30;
    public string Zone { get; init; } = "UTC";
    public bool WithReminders { get; init; }
    public Guid? SeriesId { get; init; }
}
