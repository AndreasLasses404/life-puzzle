using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Months;
using LifePuzzle.Domain.Entries;
using LifePuzzle.Domain.Months;

namespace LifePuzzle.Application.Services.CreateNextMonth;

/// <summary>
/// Creates the calendar month after the household's latest month as a copy of it: food budget, participants,
/// incomes and expenses. The new month starts as New; the source month is left untouched.
/// </summary>
public sealed class CreateNextMonthService(
    IHouseholdRepository householdRepository,
    IMemberRepository memberRepository,
    IMonthRepository monthRepository,
    IMonthEntryRepository entryRepository) : ICreateNextMonthService
{
    public async Task<Result<MonthResponse>> ExecuteAsync(CreateNextMonthCommand request, CancellationToken cancellationToken)
    {
        if (!await householdRepository.ExistsAsync(request.HouseholdId, cancellationToken))
        {
            return Result.Failure<MonthResponse>(HouseholdErrors.NotFound(request.HouseholdId));
        }

        var source = await monthRepository.GetLatestAsync(request.HouseholdId, cancellationToken);
        if (source is null)
        {
            return Result.Failure<MonthResponse>(MonthErrors.NoPreviousMonth());
        }

        var (year, monthNumber) = source.MonthNumber == 12 ? (source.Year + 1, 1) : (source.Year, source.MonthNumber + 1);
        if (year > Month.MaxYear)
        {
            return Result.Failure<MonthResponse>(MonthErrors.NextMonthOutOfRange(year, monthNumber));
        }

        var memberIds = await memberRepository.GetIdsAsync(request.HouseholdId, cancellationToken);
        if (ParticipantRules.Validate(source.ParticipantIds, memberIds) is { } error)
        {
            return Result.Failure<MonthResponse>(error);
        }

        var month = Month.Create(request.HouseholdId, year, monthNumber, source.FoodBudget, source.ParticipantIds, source.Id);
        monthRepository.Add(month);
        foreach (var entry in await entryRepository.GetByMonthAsync(source.Id, cancellationToken))
        {
            entryRepository.Add(MonthEntry.Create(month.Id, entry.Kind, entry.MemberId, entry.Description, entry.Amount));
        }

        try
        {
            // Both repositories share the request's unit of work: the month and its entries are saved together.
            await monthRepository.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConflictException)
        {
            // A concurrent request created the same month first; the unique (household, year, month) index caught it.
            return Result.Failure<MonthResponse>(MonthErrors.AlreadyExists(year, monthNumber));
        }

        return month.ToResponse();
    }
}
