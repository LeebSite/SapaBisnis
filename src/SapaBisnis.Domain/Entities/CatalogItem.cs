using SapaBisnis.Domain.Common;

namespace SapaBisnis.Domain.Entities;

/// <summary>
/// Satu item katalog v1 (Blueprint Bab 7, Tahap 4): produk atau layanan
/// yang bisa dipesan — nama, harga, deskripsi, dan status tersedia /
/// habis. Ini pengganti modul `Product` contoh dari fondasi NusaStarter
/// (modul itu tetap ada sebagai contoh, bukan katalog bisnis).
/// Item habis (`IsAvailable = false`) tidak bisa dimasukkan ke order.
/// </summary>
public class CatalogItem : AuditableEntity
{
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>Kategori bebas, mis. "Makanan", "Jasa", "Lapangan".</summary>
    public string? Category { get; set; }

    /// <summary>Harga satuan dalam rupiah.</summary>
    public decimal Price { get; set; }

    /// <summary>True = tersedia dan bisa dipesan; false = habis.</summary>
    public bool IsAvailable { get; set; } = true;
}
