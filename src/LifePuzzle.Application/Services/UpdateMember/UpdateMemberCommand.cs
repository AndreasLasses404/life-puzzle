using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Members;

namespace LifePuzzle.Application.Services.UpdateMember;

public sealed record UpdateMemberCommand(MemberKey Key, UpdateMemberRequest Body);
