using System.ComponentModel.DataAnnotations;

namespace BookingApi.Application.Contracts;

public sealed record SlotDto(TimeOnly StartTime, TimeOnly EndTime);

/// <summary>One calendar day and its free slots. A day with no slots is fully booked or unavailable.</summary>
public sealed record AvailabilityDayDto(DateOnly Date, IReadOnlyList<SlotDto> Slots);

public sealed record AvailabilityRuleDto(
    int Id,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    int SlotLengthMinutes);

public sealed class AvailabilityRuleInput
{
    [Required]
    public DayOfWeek? DayOfWeek { get; init; }

    [Required]
    public TimeOnly? StartTime { get; init; }

    [Required]
    public TimeOnly? EndTime { get; init; }

    [Range(15, 240)]
    public int SlotLengthMinutes { get; init; } = 60;
}

public sealed class ReplaceAvailabilityRulesRequest
{
    [Required]
    public List<AvailabilityRuleInput> Rules { get; init; } = [];
}

public sealed record BlockedDateDto(int Id, DateOnly Date, string? Reason);

public sealed class CreateBlockedDateRequest
{
    [Required]
    public DateOnly? Date { get; init; }

    [MaxLength(200)]
    public string? Reason { get; init; }
}
