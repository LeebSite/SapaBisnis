using SapaBisnis.Domain.Common;

namespace SapaBisnis.Domain.Entities;

/// <summary>
/// Satu baris riwayat perpindahan kartu pipeline — bukti selesai Tahap 3
/// (Blueprint Bab 8): "Kartu berpindah tahap dan tercatat riwayatnya".
/// Baris dibuat saat kartu dibuat (From = null) dan setiap kali kartu
/// pindah tahap. Nama tahap ikut disimpan apa adanya (FromStageName /
/// ToStageName) supaya riwayat tetap terbaca walau label tahap diubah
/// atau tahapnya dihapus belakangan.
/// </summary>
public class DealStageHistory : BaseEntity
{
    public Guid DealId { get; set; }

    public Deal Deal { get; set; } = null!;

    public Guid? FromPipelineStageId { get; set; }

    /// <summary>Label tahap asal saat pindah; null bila kartu baru dibuat.</summary>
    public string? FromStageName { get; set; }

    public Guid ToPipelineStageId { get; set; }

    /// <summary>Label tahap tujuan saat pindah.</summary>
    public string ToStageName { get; set; } = string.Empty;

    /// <summary>Id agent (AppUser) yang memindahkan kartu. Null bila dari sistem.</summary>
    public Guid? MovedByUserId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
