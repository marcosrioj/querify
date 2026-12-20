namespace Querify.Models.QnA.Dtos.Space;

public sealed record SpaceTextUpdateRequestDto(string Field, string Original, string Text)
{
    // Read-only text bypasses the Portal's input trimming, including for the comparison.
    public string Original { get; } = Original;
    public string Text { get; } = Text;
}
