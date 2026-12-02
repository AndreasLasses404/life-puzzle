using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Entries;
using LifePuzzle.Domain.Entries;

namespace LifePuzzle.Application.Services.CreateMonthEntry;

public sealed class CreateMonthEntryService(IMonthRepository monthRepository, IMonthEntryRepository entryRepository) : ICreateMonthEntryService
{
    public async Task<Result<MonthEntryResponse>> ExecuteAsync(CreateMonthEntryCommand request, CancellationToken cancellationToken)
    {
        var month = await monthRepository.GetAsync(request.Scope.HouseholdId, request.Scope.MonthId, cancellationToken);
        if (month is null)
        {
            return Result.Failure<MonthEntryResponse>(MonthErrors.NotFound(request.Scope.MonthId));
        }

        if (!month.ParticipantIds.Contains(request.Body.MemberId))
        {
            return Result.Failure<MonthEntryResponse>(EntryErrors.MemberNotParticipant(request.Body.MemberId));
        }

        var entry = MonthEntry.Create(month.Id, request.Scope.Kind, request.Body.MemberId, request.Body.Description, request.Body.Amount);
        entryRepository.Add(entry);
        await entryRepository.SaveChangesAsync(cancellationToken);
        return entry.ToResponse();
    }
}
