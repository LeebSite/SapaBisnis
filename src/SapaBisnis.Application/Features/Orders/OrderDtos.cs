using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Orders;

/// <summary>
/// Satu baris item di order (nama &amp; harga disalin dari katalog saat
/// order dibuat, supaya order lama tetap benar walau harga berubah).
/// </summary>
public record OrderItemDto(
    Guid CatalogItemId,
    string Name,
    decimal Price,
    int Quantity,
    decimal Subtotal)
{
    public static OrderItemDto From(OrderItem i) => new(
        i.CatalogItemId, i.Name, i.Price, i.Quantity, i.Subtotal);
}

/// <summary>
/// DTO order Tahap 4 (Blueprint Bab 7): kontak, status, total, dan
/// item-itemnya. Status: Created, Paid, Cancelled.
/// </summary>
public record OrderDto(
    Guid Id,
    Guid ContactId,
    string? ContactName,
    string ContactPhone,
    Guid? ConversationId,
    Guid? DealId,
    string Status,
    decimal Total,
    string? Notes,
    IReadOnlyList<OrderItemDto> Items,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt)
{
    public static OrderDto From(Order o) => new(
        o.Id, o.ContactId, o.Contact.Name, o.Contact.PhoneNumber,
        o.ConversationId, o.DealId, o.Status.ToString(), o.Total, o.Notes,
        o.Items.Select(OrderItemDto.From).ToList(),
        o.CreatedAt, o.UpdatedAt);
}

/// <summary>Satu baris permintaan item saat membuat order.</summary>
public record OrderItemRequest(Guid CatalogItemId, int Quantity);
