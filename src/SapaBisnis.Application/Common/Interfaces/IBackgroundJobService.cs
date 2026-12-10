namespace SapaBisnis.Application.Common.Interfaces;

/// <summary>
/// Antrean pekerjaan latar (Blueprint Bab 6, Tahap 6): broadcast dan
/// balasan AI tidak dikerjakan di dalam request HTTP, supaya webhook dan
/// endpoint tetap cepat. Implementasi Hangfire dipakai di produksi;
/// implementasi inline (langsung jalan) dipakai integration test dan
/// saat Hangfire dimatikan lewat konfigurasi.
/// </summary>
public interface IBackgroundJobService
{
    /// <summary>
    /// Antrekan kirim satu penerima broadcast. `delay` dipakai untuk
    /// membagi laju kirim (Broadcast:MessagesPerMinute).
    /// </summary>
    Task EnqueueBroadcastRecipientAsync(
        Guid broadcastId,
        Guid recipientId,
        TimeSpan delay,
        CancellationToken cancellationToken = default);

    /// <summary>Antrekan balasan AI untuk satu pesan masuk.</summary>
    Task EnqueueAiReplyAsync(
        Guid conversationId,
        Guid messageId,
        CancellationToken cancellationToken = default);
}
