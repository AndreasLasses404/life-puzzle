using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Members;

namespace LifePuzzle.Application.Queries.GetMemberById;

public interface IGetMemberByIdQuery : IQuery<MemberKey, MemberResponse>
{
}
