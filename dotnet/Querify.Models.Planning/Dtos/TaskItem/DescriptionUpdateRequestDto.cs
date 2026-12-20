namespace Querify.Models.Planning.Dtos.TaskItem;

public sealed record DescriptionUpdateRequestDto(string Etag, string Description)
{
    // Preserve the exact source including indentation and line endings during input trimming.
    public string Description { get; } = Description;
}
