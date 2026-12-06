namespace LifePuzzle.Domain.Members;

/// <summary>
/// Whether a member is an adult or a child. Children are left out of a new month's default participants.
/// It has no effect on permissions; that is <see cref="MemberRole"/>.
/// </summary>
public enum MemberKind
{
    Adult,
    Child,
}
