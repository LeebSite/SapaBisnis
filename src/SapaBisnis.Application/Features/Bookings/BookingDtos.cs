using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Bookings;

/// <summary>
/// DTO booking Tahap 4 (Blueprint Bab 7): kontak, sumber daya,
/// rentang slot waktu, dan status (Booked / Paid / Cancelled).
/// </summary>
public record BookingDto(
    Guid Id,
    Guid ContactId,
    string? ContactName,
    string ContactPhone,
    Guid? CatalogItemId,
    string? CatalogItemName,
    string Resource,
    DateTimeOffset StartAt,
    DateTimeOffset EndAt,
    string Status,
    Guid? OrderId,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt)
{
    public static BookingDto From(Booking b) => new(
        b.Id, b.ContactId, b.Contact.Name, b.Contact.PhoneNumber,
        b.CatalogItemId, b.CatalogItem?.Name, b.Resource,
        b.StartAt, b.EndAt, b.Status.ToString(), b.OrderId, b.Notes,
        b.CreatedAt, b.UpdatedAt);
}
