namespace SapaBisnis.Application.Common.Options;

/// <summary>
/// Konfigurasi Midtrans, dibaca dari section "Midtrans" di appsettings
/// atau environment (MIDTRANS__*). Tidak ada secret asli di sini —
/// server key diisi lewat environment, lihat .env.example.
/// Sandbox dulu (`IsProduction = false`); produksi hanya bila
/// `IsProduction = true` DAN server key produksi sudah diisi.
/// </summary>
public class MidtransOptions
{
    /// <summary>Server Key dari dashboard Midtrans (MIDTRANS_SERVER_KEY).</summary>
    public string ServerKey { get; set; } = string.Empty;

    /// <summary>Client Key dari dashboard Midtrans (MIDTRANS_CLIENT_KEY).</summary>
    public string ClientKey { get; set; } = string.Empty;

    /// <summary>false = sandbox (app.sandbox / api.sandbox), true = produksi.</summary>
    public bool IsProduction { get; set; }
}
