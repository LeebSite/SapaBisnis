using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Catalog;

/// <summary>
/// DTO item katalog Tahap 4 (Blueprint Bab 7): nama, harga, deskripsi,
/// kategori, dan status tersedia / habis.
/// </summary>
public record CatalogItemDto(
    Guid Id,
    string Name,
    string? Description,
    string? Category,
    decimal Price,
    bool IsAvailable,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt)
{
    public static CatalogItemDto From(CatalogItem i) => new(
        i.Id, i.Name, i.Description, i.Category, i.Price, i.IsAvailable,
        i.CreatedAt, i.UpdatedAt);
}
