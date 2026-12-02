using LifePuzzle.Application.Common;

namespace LifePuzzle.Application.Services.UnlinkMember;

/// <summary>Removes a member's account link: the member and their history stay, the account loses access.</summary>
public interface IUnlinkMemberService : IService<MemberKey, Unit>
{
}
