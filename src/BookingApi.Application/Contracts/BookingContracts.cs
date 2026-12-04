using System.ComponentModel.DataAnnotations;

namespace BookingApi.Application.Contracts;

public sealed class CreateBookingRequest
{
    [Range(1, int.MaxValue)]
    public int ServiceId { get; init; }

    [Required]
    public DateOnly? Date { get; init; }

    [Required]
    public TimeOnly? StartTime { get; init; }

    [Required]
    [MaxLength(120)]
    public string FullName { get; init; } = string.Empty;

    [Required]
    [Phone]
    [MaxLength(30)]
    public string Phone { get; init; } = string.Empty;

    [MaxLength(2000)]
    public string? Notes { get; init; }
}

public sealed record BookingDto(
    Guid Id,
    int ServiceId,
    string ServiceName,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string FullName,
    string Phone,
    string? Notes,
    string Status,
    DateTime CreatedAtUtc);
