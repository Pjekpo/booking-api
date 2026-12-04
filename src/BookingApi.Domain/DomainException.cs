namespace BookingApi.Domain;

/// <summary>
/// Thrown when an operation would break a business rule held by an entity.
/// The API turns it into a 400 Bad Request.
/// </summary>
public sealed class DomainException(string message) : Exception(message);
