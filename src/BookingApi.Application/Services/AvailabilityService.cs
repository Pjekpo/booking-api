using BookingApi.Application.Abstractions;
using BookingApi.Application.Common;
using BookingApi.Application.Contracts;
using BookingApi.Domain;
using BookingApi.Domain.Entities;

namespace BookingApi.Application.Services;

public interface IAvailabilityService
{
    Task<Result<IReadOnlyList<AvailabilityDayDto>>> GetAvailabilityAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AvailabilityRuleDto>> GetRulesAsync(CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<AvailabilityRuleDto>>> ReplaceRulesAsync(
        ReplaceAvailabilityRulesRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<BlockedDateDto>> GetUpcomingBlockedDatesAsync(CancellationToken cancellationToken);

    Task<Result<BlockedDateDto>> BlockDateAsync(CreateBlockedDateRequest request, CancellationToken cancellationToken);

    Task<Result> UnblockDateAsync(int id, CancellationToken cancellationToken);
}

public sealed class AvailabilityService(
    IAvailabilityRepository availability,
    ISlotAvailabilityQuery slotQuery,
    IUnitOfWork unitOfWork,
    IClock clock) : IAvailabilityService
{
    /// <summary>Longest range a client can request in one call (about two months of calendar).</summary>
    public const int MaxRangeDays = 62;

    public async Task<Result<IReadOnlyList<AvailabilityDayDto>>> GetAvailabilityAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken)
    {
        var today = clock.Today();

        if (to < from)
        {
            return Errors.Availability.InvalidRange("'to' must be on or after 'from'.");
        }

        if (to < today)
        {
            return Errors.Availability.InvalidRange("The range is entirely in the past.");
        }

        // Past days can never have free slots, so start the range from today.
        if (from < today)
        {
            from = today;
        }

        if (to.DayNumber - from.DayNumber + 1 > MaxRangeDays)
        {
            return Errors.Availability.InvalidRange($"The range cannot be longer than {MaxRangeDays} days.");
        }

        var slots = await slotQuery.GetAvailableSlotsAsync(from, to, clock.LocalNow, cancellationToken);
        var slotsByDate = slots
            .GroupBy(s => s.Date)
            .ToDictionary(g => g.Key, g => g.OrderBy(s => s.StartTime).Select(s => new SlotDto(s.StartTime, s.EndTime)).ToList());

        var days = new List<AvailabilityDayDto>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            days.Add(new AvailabilityDayDto(date, slotsByDate.TryGetValue(date, out var daySlots) ? daySlots : []));
        }

        return Result<IReadOnlyList<AvailabilityDayDto>>.Success(days);
    }

    public async Task<IReadOnlyList<AvailabilityRuleDto>> GetRulesAsync(CancellationToken cancellationToken)
    {
        var rules = await availability.GetRulesAsync(cancellationToken);
        return rules.OrderBy(r => r.DayOfWeek).ThenBy(r => r.StartTime).Select(r => r.ToDto()).ToList();
    }

    public async Task<Result<IReadOnlyList<AvailabilityRuleDto>>> ReplaceRulesAsync(
        ReplaceAvailabilityRulesRequest request,
        CancellationToken cancellationToken)
    {
        var replacements = new List<AvailabilityRule>();
        foreach (var input in request.Rules)
        {
            try
            {
                replacements.Add(new AvailabilityRule(
                    input.DayOfWeek!.Value,
                    input.StartTime!.Value,
                    input.EndTime!.Value,
                    input.SlotLengthMinutes));
            }
            catch (DomainException ex)
            {
                return Errors.Availability.InvalidRule(ex.Message);
            }
        }

        for (var i = 0; i < replacements.Count; i++)
        {
            for (var j = i + 1; j < replacements.Count; j++)
            {
                if (replacements[i].Overlaps(replacements[j]))
                {
                    return Errors.Availability.RulesOverlap;
                }
            }
        }

        var existing = await availability.GetRulesAsync(cancellationToken);
        availability.RemoveRules(existing);
        availability.AddRules(replacements);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var saved = replacements.OrderBy(r => r.DayOfWeek).ThenBy(r => r.StartTime).Select(r => r.ToDto()).ToList();
        return Result<IReadOnlyList<AvailabilityRuleDto>>.Success(saved);
    }

    public async Task<IReadOnlyList<BlockedDateDto>> GetUpcomingBlockedDatesAsync(CancellationToken cancellationToken)
    {
        var blocked = await availability.GetBlockedDatesFromAsync(clock.Today(), cancellationToken);
        return blocked.Select(b => b.ToDto()).ToList();
    }

    public async Task<Result<BlockedDateDto>> BlockDateAsync(
        CreateBlockedDateRequest request,
        CancellationToken cancellationToken)
    {
        var date = request.Date!.Value;
        if (date < clock.Today())
        {
            return Errors.Availability.DateInPast;
        }

        if (await availability.IsDateBlockedAsync(date, cancellationToken))
        {
            return Errors.Availability.DateAlreadyBlocked;
        }

        var blockedDate = new BlockedDate(date, request.Reason);
        availability.AddBlockedDate(blockedDate);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return blockedDate.ToDto();
    }

    public async Task<Result> UnblockDateAsync(int id, CancellationToken cancellationToken)
    {
        var blockedDate = await availability.GetBlockedDateAsync(id, cancellationToken);
        if (blockedDate is null)
        {
            return Errors.Availability.BlockedDateNotFound(id);
        }

        availability.RemoveBlockedDate(blockedDate);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
