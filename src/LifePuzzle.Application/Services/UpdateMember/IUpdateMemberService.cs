using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Members;

namespace LifePuzzle.Application.Services.UpdateMember;

public interface IUpdateMemberService : IService<UpdateMemberCommand, MemberResponse>
{
}
