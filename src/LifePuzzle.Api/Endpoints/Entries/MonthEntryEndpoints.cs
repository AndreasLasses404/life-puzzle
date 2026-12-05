using LifePuzzle.Api.Endpoints.HouseholdAccess;
using LifePuzzle.Api.Extensions;
using LifePuzzle.Application.Common;
using LifePuzzle.Application.Queries.GetMonthEntries;
using LifePuzzle.Application.Queries.GetMonthEntryById;
using LifePuzzle.Application.Services.CreateMonthEntry;
using LifePuzzle.Application.Services.DeleteMonthEntry;
using LifePuzzle.Application.Services.UpdateMonthEntry;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Entries;
using LifePuzzle.Domain.Entries;

namespace LifePuzzle.Api.Endpoints.Entries;

/// <summary>
/// Incomes and expenses are separate REST resources backed by the same use cases, parameterised by <see cref="EntryKind"/>.
/// </summary>
public sealed class MonthEntryEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        MapGroup(app, "incomes", EntryKind.Income, "Income", "Incomes");
        MapGroup(app, "expenses", EntryKind.Expense, "Expense", "Expenses");
    }

    private static void MapGroup(IEndpointRouteBuilder app, string resource, EntryKind kind, string singular, string plural)
    {
        var group = app.MapGroup($"api/households/{{householdId:guid}}/months/{{monthId:guid}}/{resource}")
            .WithTags(plural)
            .RequireHouseholdMember();
        var getByIdRoute = $"Get{singular}ById";

        group.MapGet("/", (Guid householdId, Guid monthId, IGetMonthEntriesQuery query, CancellationToken cancellationToken, int page = 1, int pageSize = 20) =>
                ToResult(query.ExecuteAsync(
                    new GetMonthEntriesRequest(new MonthEntryScope(householdId, monthId, kind), new PagedRequest(page, pageSize)),
                    cancellationToken)))
            .WithName($"Get{plural}")
            .Produces<PagedResponse<MonthEntryResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{entryId:guid}", (Guid householdId, Guid monthId, Guid entryId, IGetMonthEntryByIdQuery query, CancellationToken cancellationToken) =>
                ToResult(query.ExecuteAsync(Key(householdId, monthId, kind, entryId), cancellationToken)))
            .WithName(getByIdRoute)
            .Produces<MonthEntryResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", async (Guid householdId, Guid monthId, CreateMonthEntryRequest request, ICreateMonthEntryService service, CancellationToken cancellationToken) =>
            {
                var result = await service.ExecuteAsync(
                    new CreateMonthEntryCommand(new MonthEntryScope(householdId, monthId, kind), request),
                    cancellationToken);
                return result.IsSuccess
                    ? Results.CreatedAtRoute(getByIdRoute, new { householdId, monthId, entryId = result.Value.Id }, result.Value)
                    : result.ToProblem();
            })
            .WithName($"Create{singular}")
            .Produces<MonthEntryResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{entryId:guid}", (Guid householdId, Guid monthId, Guid entryId, UpdateMonthEntryRequest request, IUpdateMonthEntryService service, CancellationToken cancellationToken) =>
                ToResult(service.ExecuteAsync(new UpdateMonthEntryCommand(Key(householdId, monthId, kind, entryId), request), cancellationToken)))
            .WithName($"Update{singular}")
            .Produces<MonthEntryResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapDelete("/{entryId:guid}", async (Guid householdId, Guid monthId, Guid entryId, IDeleteMonthEntryService service, CancellationToken cancellationToken) =>
            {
                var result = await service.ExecuteAsync(Key(householdId, monthId, kind, entryId), cancellationToken);
                return result.IsSuccess ? Results.NoContent() : result.ToProblem();
            })
            .WithName($"Delete{singular}")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static MonthEntryKey Key(Guid householdId, Guid monthId, EntryKind kind, Guid entryId) =>
        new(new MonthEntryScope(householdId, monthId, kind), entryId);

    private static async Task<IResult> ToResult<T>(Task<Result<T>> pending)
    {
        var result = await pending;
        return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
    }
}
