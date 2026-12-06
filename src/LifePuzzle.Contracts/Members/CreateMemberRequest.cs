using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.Members;

public sealed class CreateMemberRequest
{
    [Required]
    [MaxLength(200)]
    public string Name { get; init; } = string.Empty;

    /// <summary>"Adult" (default) or "Child". Children are left out of a new month's default participants.</summary>
    [AllowedValues("Adult", "Child", null)]
    public string? Kind { get; init; }
}
