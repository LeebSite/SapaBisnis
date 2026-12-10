namespace SapaBisnis.Infrastructure.Jobs;

/// <summary>
/// Job Hangfire pengiriman broadcast (Blueprint Bab 6, Tahap 6): satu
/// eksekusi = satu penerima. Dipisah per penerima supaya satu nomor yang
/// gagal tidak menggagalkan seluruh broadcast, dan supaya Hangfire bisa
/// retry per penerima.
/// </summary>
public interface IBroadcastJob
{
    /// <summary>
    /// Kirim isi pesan broadcast yang sudah di-render ke satu kontak,
    /// lalu perbarui status penerima + hitungan broadcast. Idempotent:
    /// penerima yang sudah Sent/Failed dilewati.
    /// </summary>
    Task KirimKeKontakAsync(Guid broadcastId, Guid recipientId);
}
