using SapaBisnis.Domain.Common;

namespace SapaBisnis.Domain.Entities;

/// <summary>
/// Satu tahap di papan kanban pipeline (Blueprint Bab 2 &amp; 7).
/// Label tahap bisa diganti, ditambah, dihapus, dan diurutkan lewat API —
/// satu instalasi untuk toko online memakai "Lead - Order - Lunas -
/// Terkirim", usaha lain mengganti labelnya tanpa mengubah mesin.
/// Urutan tampil ditentukan SortOrder (0 = paling kiri).
/// </summary>
public class PipelineStage : AuditableEntity
{
    /// <summary>Label tahap yang tampil di kanban, mis. "Lead".</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Urutan kolom di papan kanban, 0 = paling kiri.</summary>
    public int SortOrder { get; set; }

    public ICollection<Deal> Deals { get; set; } = new List<Deal>();
}
