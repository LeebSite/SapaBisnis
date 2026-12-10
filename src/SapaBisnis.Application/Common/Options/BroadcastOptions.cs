namespace SapaBisnis.Application.Common.Options;

/// <summary>
/// Konfigurasi broadcast (Blueprint Bab 5 &amp; 7, Tahap 6), dibaca dari
/// section "Broadcast" di appsettings atau environment (Broadcast__*).
/// Batas laju kirim melindungi nomor dari pembatasan Meta: jangan naikkan
/// jauh di atas 20 pesan/menit tanpa memahami aturan template Meta.
/// </summary>
public class BroadcastOptions
{
    /// <summary>Jumlah maksimal pesan broadcast yang dikirim per menit.</summary>
    public int MessagesPerMinute { get; set; } = 20;

    /// <summary>Jumlah maksimal penerima dalam satu broadcast.</summary>
    public int MaxRecipientsPerBroadcast { get; set; } = 500;
}
