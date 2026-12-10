using SapaBisnis.Domain.Common;

namespace SapaBisnis.Domain.Entities;

/// <summary>
/// Satu dokumen FAQ toko (Blueprint Bab 7, Tahap 6): sumber jawaban AI
/// agent. AI hanya menjawab dari FAQ ini + katalog + slot booking —
/// di luar itu AI menyerahkan percakapan ke manusia (handoff).
/// `Keywords` berisi kata kunci tambahan yang dipisah koma, mis.
/// "jam buka, buka jam berapa, operasional".
/// </summary>
public class FaqDocument : AuditableEntity
{
    /// <summary>Pertanyaan, mis. "Jam berapa toko buka?"</summary>
    public string Question { get; set; } = string.Empty;

    /// <summary>Jawaban yang dikirim AI apa adanya bila FAQ ini cocok.</summary>
    public string Answer { get; set; } = string.Empty;

    /// <summary>Kata kunci tambahan, dipisah koma. Boleh kosong.</summary>
    public string? Keywords { get; set; }

    /// <summary>False = FAQ tidak dipakai AI.</summary>
    public bool IsActive { get; set; } = true;
}
