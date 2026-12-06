using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Months;
using LifePuzzle.Domain.Months;

namespace LifePuzzle.Application.Services.SetMonthStatus;

public sealed class SetMonthStatusService(IMonthRepository monthRepository, TimeProvider timeProvider) : ISetMonthStatusService
{
    public async Task<Result<MonthResponse>> ExecuteAsync(SetMonthStatusCommand request, CancellationToken cancellationToken)
    {
        // New is not a status anyone can set; it is only the state a month starts in.
        MonthStatus status;
        switch (request.Body.Status)
        {
            case nameof(MonthStatus.Open):
                status = MonthStatus.Open;
                break;
            case nameof(MonthStatus.Settled):
                status = MonthStatus.Settled;
                break;
            default:
                return Result.Failure<MonthResponse>(MonthErrors.InvalidStatus(request.Body.Status));
        }

        var month = await monthRepository.GetAsync(request.Key.HouseholdId, request.Key.MonthId, cancellationToken);
        if (month is null)
        {
            return Result.Failure<MonthResponse>(MonthErrors.NotFound(request.Key.MonthId));
        }

        if (status == MonthStatus.Settled)
        {
            if (month.IsSettled)
            {
                return month.ToResponse();
            }

            month.Settle(timeProvider.GetUtcNow());
        }
        else
        {
            if (month.Status == MonthStatus.Open)
            {
                return month.ToResponse();
            }

            month.Reopen();
        }

        await monthRepository.SaveChangesAsync(cancellationToken);
        return month.ToResponse();
    }
}
