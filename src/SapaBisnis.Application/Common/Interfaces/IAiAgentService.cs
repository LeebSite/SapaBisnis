namespace SapaBisnis.Application.Common.Interfaces;

/// <summary>
/// Hasil balasan AI untuk satu pesan pelanggan. AI hanya boleh menjawab
/// dari FAQ + katalog + slot (Blueprint Bab 4); di luar itu ia harus
/// handoff — `ShouldHandoff = true` dan tidak ada `Text` untuk pelanggan,
/// handler yang mengirim pesan handoff standar.
/// </summary>
public record AiReply(string? Text, bool ShouldHandoff, string? HandoffReason);

/// <summary>
/// AI agent percakapan (Blueprint Bab 6, Tahap 6). Dua implementasi:
/// rule-based (bawaan, tanpa kunci API) dan Semantic Kernel + OpenAI
/// (bila `Ai:Provider = openai`). Keduanya menjawab dari sumber yang sama
/// — FAQ, katalog, slot booking — dan handoff di luar cakupan.
/// </summary>
public interface IAiAgentService
{
    /// <summary>Susun balasan untuk satu pesan pelanggan dalam satu percakapan.</summary>
    Task<AiReply> BalasAsync(
        Guid conversationId,
        string pesanPelanggan,
        CancellationToken cancellationToken = default);
}
