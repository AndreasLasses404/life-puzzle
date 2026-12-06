using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Months;
using LifePuzzle.Domain.Months;

namespace LifePuzzle.Application.Services.CreateMonth;

public sealed class CreateMonthService(IHouseholdRepository householdRepository, IMemberRepository memberRepository, IMonthRepository monthRepository) : ICreateMonthService
{
    public async Task<Result<MonthResponse>> ExecuteAsync(CreateMonthCommand request, CancellationToken cancellationToken)
    {
        if (!await householdRepository.ExistsAsync(request.HouseholdId, cancellationToken))
        {
            return Result.Failure<MonthResponse>(HouseholdErrors.NotFound(request.HouseholdId));
        }

        var body = request.Body;
        if (await monthRepository.ExistsAsync(request.HouseholdId, body.Year, body.Month, cancellationToken))
        {
            return Result.Failure<MonthResponse>(MonthErrors.AlreadyExists(body.Year, body.Month));
        }

        var memberIds = await memberRepository.GetIdsAsync(request.HouseholdId, cancellationToken);
        var participantIds = body.ParticipantIds?.Distinct().ToList() ?? (await memberRepository.GetAdultIdsAsync(request.HouseholdId, cancellationToken)).ToList();
        if (ParticipantRules.Validate(participantIds, memberIds) is { } error)
        {
            return Result.Failure<MonthResponse>(error);
        }

        var month = Month.Create(request.HouseholdId, body.Year, body.Month, body.FoodBudget, participantIds);
        monthRepository.Add(month);
        await monthRepository.SaveChangesAsync(cancellationToken);
        return month.ToResponse();
    }
}
