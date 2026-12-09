using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Payments;

/// <summary>
/// DTO pembayaran Tahap 5 (Blueprint Bab 7): satu percobaan bayar QRIS
/// untuk satu order. Status mengikuti `transaction_status` Midtrans
/// (pending / settlement / capture / deny / cancel / expire).
/// </summary>
public record PaymentDto(
    Guid Id,
    Guid OrderId,
    Guid? BookingId,
    string MidtransOrderId,
    string? TransactionId,
    string PaymentType,
    string Status,
    decimal GrossAmount,
    string? QrCodeUrl,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt)
{
    public static PaymentDto From(Payment p) => new(
        p.Id, p.OrderId, p.BookingId, p.MidtransOrderId, p.TransactionId,
        p.PaymentType, p.Status, p.GrossAmount, p.QrCodeUrl,
        p.CreatedAt, p.UpdatedAt);
}
