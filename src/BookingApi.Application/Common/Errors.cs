namespace BookingApi.Application.Common;

/// <summary>Every expected failure in one place, so codes stay consistent across the API.</summary>
public static class Errors
{
    public static class Auth
    {
        public static readonly Error EmailTaken =
            Error.Conflict("auth.email_taken", "An account with this email already exists.");

        // Same message for unknown email and wrong password, so the API does not reveal which accounts exist.
        public static readonly Error InvalidCredentials =
            Error.Unauthorized("auth.invalid_credentials", "Email or password is incorrect.");

        public static readonly Error UserNotFound =
            Error.NotFound("auth.user_not_found", "The signed-in user no longer exists.");
    }

    public static class Services
    {
        public static Error NotFound(int id) =>
            Error.NotFound("services.not_found", $"Service {id} was not found.");

        public static readonly Error NameTaken =
            Error.Conflict("services.name_taken", "A service with this name already exists.");
    }

    public static class Availability
    {
        public static Error InvalidRange(string message) =>
            Error.Validation("availability.invalid_range", message);

        public static Error InvalidRule(string message) =>
            Error.Validation("availability.invalid_rule", message);

        public static readonly Error RulesOverlap =
            Error.Validation("availability.rules_overlap", "Two availability windows overlap on the same day.");

        public static readonly Error DateInPast =
            Error.Validation("availability.date_in_past", "You cannot block a date in the past.");

        public static readonly Error DateAlreadyBlocked =
            Error.Conflict("availability.date_already_blocked", "This date is already blocked.");

        public static Error BlockedDateNotFound(int id) =>
            Error.NotFound("availability.blocked_date_not_found", $"Blocked date {id} was not found.");
    }

    public static class Bookings
    {
        public static readonly Error NotFound =
            Error.NotFound("bookings.not_found", "Booking not found.");

        public static readonly Error SlotInPast =
            Error.Validation("bookings.slot_in_past", "Please choose a time in the future.");

        public static readonly Error SlotUnavailable =
            Error.Conflict("bookings.slot_unavailable", "That time slot is no longer available. Please choose another.");

        public static readonly Error AlreadyCancelled =
            Error.Conflict("bookings.already_cancelled", "This booking is already cancelled.");

        public static readonly Error AlreadyStarted =
            Error.Validation("bookings.already_started", "A booking cannot be cancelled once it has started.");

        public static readonly Error ChangedByAnotherUser =
            Error.Conflict("bookings.concurrency", "This booking was changed by someone else. Reload and try again.");
    }
}
