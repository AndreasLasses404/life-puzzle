using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.Members;

public sealed class UpdateMemberRequest
{
    [Required]
    [MaxLength(200)]
    public string Name { get; init; } = string.Empty;

    /// <summary>"Adult" or "Child". Omit it to keep the member's current kind. The owner cannot be a child.</summary>
    [AllowedValues("Adult", "Child", null)]
    public string? Kind { get; init; }
}
