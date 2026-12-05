using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Repositories;

namespace LifePuzzle.Application.Services.DeleteMonth;

public sealed class DeleteMonthService(IMonthRepository monthRepository) : IDeleteMonthService
{
    public async Task<Result<Unit>> ExecuteAsync(MonthKey request, CancellationToken cancellationToken)
    {
        var month = await monthRepository.GetAsync(request.HouseholdId, request.MonthId, cancellationToken);
        if (month is null)
        {
            return Result.Failure<Unit>(MonthErrors.NotFound(request.MonthId));
        }

        if (month.IsSettled)
        {
            return Result.Failure<Unit>(MonthErrors.Settled());
        }

        monthRepository.Remove(month);
        await monthRepository.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
