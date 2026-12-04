using System.ComponentModel.DataAnnotations;

namespace BookingApi.Application.Contracts;

public sealed record ServiceDto(
    int Id,
    string Name,
    string? Description,
    int DurationMinutes,
    decimal Price,
    bool IsActive);

public sealed class SaveServiceRequest
{
    [Required]
    [MaxLength(120)]
    public string Name { get; init; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; init; }

    [Range(15, 480)]
    public int DurationMinutes { get; init; } = 60;

    [Range(typeof(decimal), "0", "100000")]
    public decimal Price { get; init; }
}
