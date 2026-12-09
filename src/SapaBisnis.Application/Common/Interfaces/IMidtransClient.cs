using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Application.Common.Interfaces;

/// <summary>Hasil charge QRIS dari Midtrans (Core API `POST /v2/charge`).</summary>
public sealed record MidtransChargeResult(
    string TransactionId,
    string MidtransOrderId,
    string TransactionStatus,
    string? QrCodeUrl);

/// <summary>
/// Client Midtrans Core API — Tahap 5 hanya memakai QRIS
/// (`payment_type = "qris"`). Implementasi gagal cepat bila Server Key
/// belum diisi, supaya salah konfigurasi ketahuan sebelum ada order
/// yang dikira sudah bisa dibayar.
/// </summary>
public interface IMidtransClient
{
    /// <summary>
    /// Buat transaksi QRIS untuk satu order. Mengembalikan URL gambar QR
    /// yang bisa ditampilkan ke pelanggan. Gagal (502) bila Midtrans
    /// tidak bisa dihubungi atau menolak charge.
    /// </summary>
    Task<Result<MidtransChargeResult>> CreateQrisChargeAsync(
        string midtransOrderId, decimal grossAmount, CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifikasi `signature_key` notifikasi Midtrans:
    /// SHA512(order_id + status_code + gross_amount + ServerKey),
    /// dibandingkan dengan `signature_key` yang dikirim Midtrans.
    /// </summary>
    bool VerifyNotificationSignature(string orderId, string statusCode, string grossAmount, string signatureKey);
}
