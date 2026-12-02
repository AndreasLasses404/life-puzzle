using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Members;

namespace LifePuzzle.Application.Services.CreateMember;

public interface ICreateMemberService : IService<CreateMemberCommand, MemberResponse>
{
}
