namespace Querify.Models.Planning.Dtos.TaskItem;

public sealed record TaskPageDto(TaskListDto[] Lists, TaskItemDto[] Tasks, int TotalCount, TaskSummaryDto Summary);
