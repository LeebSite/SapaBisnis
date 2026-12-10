namespace SapaBisnis.Application.Common.Options;

/// <summary>
/// Konfigurasi WhatsApp, dibaca dari section "WhatsApp" di appsettings
/// atau environment (WHATSAPP__* / WhatsApp__*). Tidak ada secret asli di sini —
/// semua token diisi lewat environment, lihat .env.example.
/// </summary>
public class WhatsAppOptions
{
    /// <summary>Provider aktif: "cloud" (Meta Cloud API, default) atau "evolution".</summary>
    public string Provider { get; set; } = "cloud";

    /// <summary>Token akses Meta Cloud API (WHATSAPP_CLOUD_TOKEN).</summary>
    public string CloudToken { get; set; } = string.Empty;

    /// <summary>ID nomor telepon bisnis Meta (WHATSAPP_CLOUD_PHONE_NUMBER_ID).</summary>
    public string CloudPhoneNumberId { get; set; } = string.Empty;

    /// <summary>
    /// Token verifikasi webhook Meta — harus sama dengan yang diisi
    /// di Meta for Developers saat mendaftarkan webhook.
    /// </summary>
    public string VerifyToken { get; set; } = string.Empty;

    /// <summary>
    /// App Secret aplikasi Meta (WHATSAPP_CLOUD_APP_SECRET) — dipakai
    /// memverifikasi signature webhook `X-Hub-Signature-256` (HMAC-SHA256
    /// atas isi body mentah). Kosong = verifikasi dimatikan (hanya untuk
    /// development; webhook tetap menerima pesan tapi tercatat warning).
    /// </summary>
    public string CloudAppSecret { get; set; } = string.Empty;

    /// <summary>Alamat Evolution API, mis. http://evolution:8080 di Docker.</summary>
    public string EvolutionUrl { get; set; } = "http://localhost:8082";

    /// <summary>Kunci API Evolution (AUTHENTICATION_API_KEY).</summary>
    public string EvolutionApiKey { get; set; } = string.Empty;

    /// <summary>Nama instance Evolution (default: "default").</summary>
    public string EvolutionInstance { get; set; } = "default";
}
