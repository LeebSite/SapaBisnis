using SapaBisnis.Domain.Common;

namespace SapaBisnis.Domain.Entities;

/// <summary>Status booking Tahap 4. Dibayar berubah otomatis oleh webhook
/// Midtrans di Tahap 5 (bila booking terikat order yang lunas).</summary>
public enum BookingStatus
{
    Booked = 0,
    Paid = 1,
    Cancelled = 2
}

/// <summary>
/// Satu slot booking (Blueprint Bab 7, Tahap 4): satu kontak memesan
/// satu sumber daya (`Resource`, mis. "Lapangan 1" atau "Ruang
/// Konsultasi") pada rentang waktu `StartAt`–`EndAt`. Anti double
/// booking: dua booking aktif di resource dan rentang waktu yang sama
/// tidak boleh sama-sama berhasil — dicek di dalam transaksi database
/// saat booking dibuat (lihat `CreateBookingCommand`). Batasan: tidak
/// ada unique constraint database per jam — cek dilakukan di handler
/// dalam transaksi; dua request yang benar-benar bersamaan masih bisa
/// lolos bila database tidak menjalankan transaksi Serializable.
/// </summary>
public class Booking : AuditableEntity
{
    public Guid ContactId { get; set; }

    public Contact Contact { get; set; } = null!;

    /// <summary>Item layanan yang dibooking, bila ada di katalog.</summary>
    public Guid? CatalogItemId { get; set; }

    public CatalogItem? CatalogItem { get; set; }

    /// <summary>Sumber daya yang dibooking, mis. "Lapangan 1".</summary>
    public string Resource { get; set; } = string.Empty;

    public DateTimeOffset StartAt { get; set; }

    public DateTimeOffset EndAt { get; set; }

    public BookingStatus Status { get; set; } = BookingStatus.Booked;

    /// <summary>Order pembayaran booking ini, bila dibuat bersama order.</summary>
    public Guid? OrderId { get; set; }

    public Order? Order { get; set; }

    public string? Notes { get; set; }
}
