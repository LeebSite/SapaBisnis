namespace SapaBisnis.Infrastructure.Jobs;

/// <summary>
/// Job Hangfire balasan AI (Blueprint Bab 7, Tahap 6): satu eksekusi =
/// satu pesan masuk. Dijalankan sebagai job supaya webhook WhatsApp
/// tetap cepat — AI (terutama provider openai) boleh lambat tanpa
/// membuat Meta mengirim ulang webhook.
/// </summary>
public interface IAiReplyJob
{
    /// <summary>Susun dan kirim balasan AI untuk satu pesan masuk.</summary>
    Task BalasAsync(Guid conversationId, Guid messageId);
}
