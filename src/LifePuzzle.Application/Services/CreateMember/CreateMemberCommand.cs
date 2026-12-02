using LifePuzzle.Contracts.Members;

namespace LifePuzzle.Application.Services.CreateMember;

public sealed record CreateMemberCommand(Guid HouseholdId, CreateMemberRequest Body);
