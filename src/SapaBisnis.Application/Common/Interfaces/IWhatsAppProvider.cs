using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Application.Common.Interfaces;

/// <summary>
/// Pengirim pesan WhatsApp. Satu interface, dua implementasi:
/// Meta Cloud API (utama, resmi) dan Evolution API / WAHA (scan QR).
/// Ganti provider cukup dari konfigurasi "WhatsApp:Provider",
/// tanpa mengubah modul lain (Blueprint Bab 4).
/// </summary>
public interface IWhatsAppProvider
{
    /// <summary>Nama provider aktif: "cloud" atau "evolution".</summary>
    string ProviderName { get; }

    /// <summary>
    /// Kirim pesan teks ke satu nomor.
    /// Nomor boleh dalam format apa saja — implementasi menormalkannya dulu.
    /// </summary>
    Task<Result> SendTextMessageAsync(string toPhoneNumber, string body, CancellationToken cancellationToken = default);
}
