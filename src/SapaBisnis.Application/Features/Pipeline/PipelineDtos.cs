using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Pipeline;

/// <summary>
/// DTO tahap pipeline Tahap 3 (Blueprint Bab 2 &amp; 7): label tahap
/// yang bisa diganti + urutan kolom di kanban.
/// </summary>
public record PipelineStageDto(
    Guid Id,
    string Name,
    int SortOrder,
    int DealCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt)
{
    public static PipelineStageDto From(PipelineStage s, int dealCount = 0) => new(
        s.Id, s.Name, s.SortOrder, dealCount, s.CreatedAt, s.UpdatedAt);
}

/// <summary>
/// Satu kartu deal di kanban: judul, nilai rupiah, kontak pemilik kartu,
/// tahap, dan posisi di dalam tahapnya.
/// </summary>
public record DealDto(
    Guid Id,
    Guid ContactId,
    string? ContactName,
    string ContactPhone,
    Guid PipelineStageId,
    string StageName,
    string Title,
    decimal Value,
    string? Notes,
    int Position,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt)
{
    public static DealDto From(Deal d) => new(
        d.Id, d.ContactId, d.Contact.Name, d.Contact.PhoneNumber,
        d.PipelineStageId, d.PipelineStage.Name, d.Title, d.Value,
        d.Notes, d.Position, d.CreatedAt, d.UpdatedAt);
}

/// <summary>Satu baris riwayat perpindahan kartu.</summary>
public record DealHistoryDto(
    Guid Id,
    string? FromStageName,
    string ToStageName,
    DateTimeOffset CreatedAt)
{
    public static DealHistoryDto From(DealStageHistory h) => new(
        h.Id, h.FromStageName, h.ToStageName, h.CreatedAt);
}

/// <summary>Detail kartu deal + riwayat pindah tahapnya, terbaru dulu.</summary>
public record DealDetailDto(
    DealDto Deal,
    IReadOnlyList<DealHistoryDto> History);

/// <summary>
/// Satu kolom kanban: tahap + kartu-kartunya urut posisi. Field tahap
/// diratakan (stageId/stageName/sortOrder) sesuai kontrak yang dipakai
/// halaman /pipeline di web — bentuk bersarang stage{...} membuat
/// kolom tampil tanpa nama dan id di frontend.
/// </summary>
public record PipelineColumnDto(
    Guid StageId,
    string StageName,
    int SortOrder,
    IReadOnlyList<DealDto> Deals);

/// <summary>Papan kanban lengkap: semua tahap urut SortOrder.</summary>
public record PipelineBoardDto(IReadOnlyList<PipelineColumnDto> Columns);
