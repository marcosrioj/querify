namespace Querify.Models.Planning.Dtos.TaskItem;

public sealed record TaskSummaryDto(int Today, int Done, int Overdue, int Next);
