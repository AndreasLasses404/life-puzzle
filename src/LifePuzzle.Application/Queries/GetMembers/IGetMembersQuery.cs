using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Members;

namespace LifePuzzle.Application.Queries.GetMembers;

public interface IGetMembersQuery : IQuery<GetMembersRequest, PagedResponse<MemberResponse>>
{
}
