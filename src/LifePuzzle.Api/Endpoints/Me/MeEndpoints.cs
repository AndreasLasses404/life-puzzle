using LifePuzzle.Api.Extensions;
using LifePuzzle.Application.Common;
using LifePuzzle.Application.Queries.GetMyInvitations;
using LifePuzzle.Application.Services.AcceptInvitation;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Households;
using LifePuzzle.Contracts.Invitations;

namespace LifePuzzle.Api.Endpoints.Me;

/// <summary>
/// The invited person's side: the frontend lists and accepts pending invitations right after sign-in,
/// so the person never has to do anything.
/// </summary>
public sealed class MeEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/me").WithTags("Me");

        group.MapGet("/invitations", GetMyInvitationsAsync)
            .WithName("GetMyInvitations")
            .Produces<PagedResponse<MyInvitationResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/invitations/{invitationId:guid}/acceptance", AcceptInvitationAsync)
            .WithName("AcceptInvitation")
            .Produces<HouseholdResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> GetMyInvitationsAsync(
        IGetMyInvitationsQuery query,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = 20)
    {
        var result = await query.ExecuteAsync(new PagedRequest(page, pageSize), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<IResult> AcceptInvitationAsync(
        Guid invitationId,
        IAcceptInvitationService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ExecuteAsync(invitationId, cancellationToken);
        return result.IsSuccess
            ? Results.CreatedAtRoute("GetHouseholdById", new { householdId = result.Value.Id }, result.Value)
            : result.ToProblem();
    }
}
