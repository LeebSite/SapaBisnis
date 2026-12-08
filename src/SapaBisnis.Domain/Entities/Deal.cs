using SapaBisnis.Domain.Common;

namespace SapaBisnis.Domain.Entities;

/// <summary>
/// Satu kartu di papan kanban: satu kontak yang sedang ditindaklanjuti
/// di satu tahap pipeline (Blueprint Bab 7: "kartu per kontak / order").
/// Kaitan ke Order menyusul di Tahap 4; di Tahap 3 kartu menempel ke
/// kontak dengan judul, nilai, dan catatan bebas.
/// Position = urutan kartu di dalam satu tahap (0 = paling atas);
/// kartu baru selalu masuk di bawah (Position terbesar + 1).
/// </summary>
public class Deal : AuditableEntity
{
    public Guid ContactId { get; set; }

    public Contact Contact { get; set; } = null!;

    public Guid PipelineStageId { get; set; }

    public PipelineStage PipelineStage { get; set; } = null!;

    /// <summary>Judul kartu, mis. "Order 2 kaos polos — Budi".</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Nilai deal dalam rupiah. Boleh 0 bila belum ada angka pasti.</summary>
    public decimal Value { get; set; }

    public string? Notes { get; set; }

    /// <summary>Urutan kartu di dalam tahapnya (0 = paling atas).</summary>
    public int Position { get; set; }

    public ICollection<DealStageHistory> History { get; set; } = new List<DealStageHistory>();
}
