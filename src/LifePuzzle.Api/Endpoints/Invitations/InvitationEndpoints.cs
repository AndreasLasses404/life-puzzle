using LifePuzzle.Api.Endpoints.HouseholdAccess;
using LifePuzzle.Api.Extensions;
using LifePuzzle.Application.Common;
using LifePuzzle.Application.Queries.GetInvitationById;
using LifePuzzle.Application.Queries.GetInvitations;
using LifePuzzle.Application.Services.CreateInvitation;
using LifePuzzle.Application.Services.DeleteInvitation;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Invitations;

namespace LifePuzzle.Api.Endpoints.Invitations;

/// <summary>The owner's side of invitations: invite by email, see pending invitations, revoke.</summary>
public sealed class InvitationEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/households/{householdId:guid}/invitations")
            .WithTags("Invitations")
            .RequireHouseholdMember();

        group.MapGet("/", GetInvitationsAsync)
            .WithName("GetInvitations")
            .RequireHouseholdOwner()
            .Produces<PagedResponse<InvitationResponse>>(StatusCodes.Status200OK);

        group.MapGet("/{invitationId:guid}", GetInvitationByIdAsync)
            .WithName("GetInvitationById")
            .RequireHouseholdOwner()
            .Produces<InvitationResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateInvitationAsync)
            .WithName("CreateInvitation")
            .RequireHouseholdOwner()
            .Produces<InvitationResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapDelete("/{invitationId:guid}", DeleteInvitationAsync)
            .WithName("DeleteInvitation")
            .RequireHouseholdOwner()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> GetInvitationsAsync(
        Guid householdId,
        IGetInvitationsQuery query,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = 20)
    {
        var result = await query.ExecuteAsync(new GetInvitationsRequest(householdId, new PagedRequest(page, pageSize)), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> GetInvitationByIdAsync(
        Guid householdId,
        Guid invitationId,
        IGetInvitationByIdQuery query,
        CancellationToken cancellationToken)
    {
        var result = await query.ExecuteAsync(new InvitationKey(householdId, invitationId), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> CreateInvitationAsync(
        Guid householdId,
        CreateInvitationRequest request,
        ICreateInvitationService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new CreateInvitationCommand(householdId, request), cancellationToken);
        return result.IsSuccess
            ? Results.CreatedAtRoute("GetInvitationById", new { householdId, invitationId = result.Value.Id }, result.Value)
            : result.ToProblem();
    }

    private static async Task<IResult> DeleteInvitationAsync(
        Guid householdId,
        Guid invitationId,
        IDeleteInvitationService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(new InvitationKey(householdId, invitationId), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : result.ToProblem();
    }
}
