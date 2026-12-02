using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.Members;

public sealed class CreateMemberRequest
{
    [Required]
    [MaxLength(200)]
    public string Name { get; init; } = string.Empty;
}
