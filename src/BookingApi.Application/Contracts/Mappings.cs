using BookingApi.Domain.Entities;

namespace BookingApi.Application.Contracts;

internal static class Mappings
{
    public static UserDto ToDto(this User user) =>
        new(user.Id, user.Email, user.FullName, user.Role.ToString());

    public static ServiceDto ToDto(this ServiceOffering service) =>
        new(service.Id, service.Name, service.Description, service.DurationMinutes, service.Price, service.IsActive);

    public static AvailabilityRuleDto ToDto(this AvailabilityRule rule) =>
        new(rule.Id, rule.DayOfWeek, rule.StartTime, rule.EndTime, rule.SlotLengthMinutes);

    public static BlockedDateDto ToDto(this BlockedDate blockedDate) =>
        new(blockedDate.Id, blockedDate.Date, blockedDate.Reason);

    public static BookingDto ToDto(this Booking booking, string serviceName) =>
        new(
            booking.Id,
            booking.ServiceId,
            serviceName,
            booking.Date,
            booking.StartTime,
            booking.EndTime,
            booking.FullName,
            booking.Phone,
            booking.Notes,
            booking.Status.ToString(),
            booking.CreatedAtUtc);
}
