using SapaBisnis.Domain.Common;

namespace SapaBisnis.Domain.Entities;

/// <summary>
/// Status pembayaran mengikuti `transaction_status` Midtrans apa adanya
/// (pending / settlement / capture / deny / cancel / expire / failure /
/// refund / chargeback). `Paid` di order hanya diisi bila status di sini
/// `settlement` (atau `capture` untuk kartu) — lihat handler webhook.
/// </summary>
public static class PaymentStatuses
{
    public const string Pending = "pending";
    public const string Settlement = "settlement";
    public const string Capture = "capture";
    public const string Deny = "deny";
    public const string Cancel = "cancel";
    public const string Expire = "expire";
    public const string Failure = "failure";
}

/// <summary>
/// Satu pembayaran QRIS Midtrans untuk satu order (Blueprint Bab 7,
/// Tahap 5). `MidtransOrderId` unik dan dipakai Midtrans untuk
/// mencocokkan webhook kembali ke baris ini. `QrCodeUrl` adalah URL
/// gambar QR dari Midtrans (`generate-qr-code`) yang ditampilkan di
/// halaman order supaya pelanggan bisa scan dan bayar.
/// </summary>
public class Payment : AuditableEntity
{
    public Guid OrderId { get; set; }

    public Order Order { get; set; } = null!;

    /// <summary>Booking yang dibayar lewat order ini, bila ada.</summary>
    public Guid? BookingId { get; set; }

    public Booking? Booking { get; set; }

    /// <summary>
    /// Nomor order di Midtrans, unik. Format: `SB-{8 digit pertama Id order}`.
    /// Satu order bisa punya beberapa percobaan bayar (bila yang pertama
    /// kedaluwarsa), jadi yang unik adalah nomor Midtrans, bukan OrderId.
    /// </summary>
    public string MidtransOrderId { get; set; } = string.Empty;

    /// <summary>ID transaksi dari Midtrans, diisi dari webhook.</summary>
    public string? TransactionId { get; set; }

    /// <summary>Metode pembayaran Midtrans — Tahap 5 hanya "qris".</summary>
    public string PaymentType { get; set; } = "qris";

    /// <summary>Status mentah dari Midtrans, lihat <see cref="PaymentStatuses"/>.</summary>
    public string Status { get; set; } = PaymentStatuses.Pending;

    /// <summary>Nominal yang ditagih, sama dengan Order.Total saat dibuat.</summary>
    public decimal GrossAmount { get; set; }

    /// <summary>URL gambar QR dari Midtrans (action `generate-qr-code`).</summary>
    public string? QrCodeUrl { get; set; }
}
