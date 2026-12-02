using LifePuzzle.Api.Endpoints.HouseholdAccess;
using LifePuzzle.Api.Extensions;
using LifePuzzle.Application.Common;
using LifePuzzle.Application.Queries.GetMemberById;
using LifePuzzle.Application.Queries.GetMembers;
using LifePuzzle.Application.Services.CreateMember;
using LifePuzzle.Application.Services.DeleteMember;
using LifePuzzle.Application.Services.UnlinkMember;
using LifePuzzle.Application.Services.UpdateMember;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Members;

namespace LifePuzzle.Api.Endpoints.Members;

public sealed class MemberEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/households/{householdId:guid}/members")
            .WithTags("Members")
            .RequireHouseholdMember();

        group.MapGet("/", GetMembersAsync)
            .WithName("GetMembers")
            .Produces<PagedResponse<MemberResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{memberId:guid}", GetMemberByIdAsync)
            .WithName("GetMemberById")
            .Produces<MemberResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateMemberAsync)
            .WithName("CreateMember")
            .RequireHouseholdOwner()
            .Produces<MemberResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{memberId:guid}", UpdateMemberAsync)
            .WithName("UpdateMember")
            .RequireHouseholdOwner()
            .Produces<MemberResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/{memberId:guid}", DeleteMemberAsync)
            .WithName("DeleteMember")
            .RequireHouseholdOwner()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapDelete("/{memberId:guid}/user-link", UnlinkMemberAsync)
            .WithName("UnlinkMember")
            .RequireHouseholdOwner()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> GetMembersAsync(
        Guid householdId,
        IGetMembersQuery query,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = 20)
    {
        var result = await query.ExecuteAsync(new GetMembersRequest(householdId, new PagedRequest(page, pageSize)), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> GetMemberByIdAsync(
        Guid householdId,
        Guid memberId,
        IGetMemberByIdQuery query,
        CancellationToken cancellationToken)
    {
        var result = await query.ExecuteAsync(new MemberKey(householdId, memberId), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> CreateMemberAsync(
        Guid householdId,
        CreateMemberRequest request,
        ICreateMemberService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new CreateMemberCommand(householdId, request), cancellationToken);
        return result.IsSuccess
            ? Results.CreatedAtRoute("GetMemberById", new { householdId, memberId = result.Value.Id }, result.Value)
            : result.ToProblem();
    }

    private static async Task<IResult> UpdateMemberAsync(
        Guid householdId,
        Guid memberId,
        UpdateMemberRequest request,
        IUpdateMemberService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new UpdateMemberCommand(new MemberKey(householdId, memberId), request), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> DeleteMemberAsync(
        Guid householdId,
        Guid memberId,
        IDeleteMemberService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new MemberKey(householdId, memberId), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : result.ToProblem();
    }

    private static async Task<IResult> UnlinkMemberAsync(
        Guid householdId,
        Guid memberId,
        IUnlinkMemberService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new MemberKey(householdId, memberId), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : result.ToProblem();
    }
}
