using SapaBisnis.Domain.Common;

namespace SapaBisnis.Domain.Entities;

/// <summary>Status order Tahap 4. Dibayar berubah otomatis oleh webhook
/// Midtrans di Tahap 5; Dibatalkan bisa dari agent.</summary>
public enum OrderStatus
{
    Created = 0,
    Paid = 1,
    Cancelled = 2
}

/// <summary>
/// Satu order dari chat (Blueprint Bab 7, Tahap 4): dibuat agent (atau
/// AI di Tahap 6) untuk satu kontak, berisi satu atau beberapa item
/// katalog. Total dihitung server dari harga katalog saat order dibuat
/// — bukan dari angka yang dikirim client. Kaitan ke `DealId` opsional:
/// order bisa dibuat dari kartu kanban, dan Tahap 5 menggerakkan kartu
/// itu saat order lunas.
/// </summary>
public class Order : AuditableEntity
{
    public Guid ContactId { get; set; }

    public Contact Contact { get; set; } = null!;

    /// <summary>Percakapan asal order, bila dibuat dari chat.</summary>
    public Guid? ConversationId { get; set; }

    public Conversation? Conversation { get; set; }

    /// <summary>Kartu kanban asal order, bila dibuat dari pipeline.</summary>
    public Guid? DealId { get; set; }

    public Deal? Deal { get; set; }

    public OrderStatus Status { get; set; } = OrderStatus.Created;

    /// <summary>Total order dalam rupiah (jumlah subtotal item).</summary>
    public decimal Total { get; set; }

    public string? Notes { get; set; }

    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
}

/// <summary>
/// Satu baris item di dalam order. Nama dan harga disalin (snapshot)
/// dari katalog saat order dibuat, supaya order lama tetap benar
/// walau harga katalog berubah atau item dihapus.
/// </summary>
public class OrderItem : BaseEntity
{
    public Guid OrderId { get; set; }

    public Order Order { get; set; } = null!;

    public Guid CatalogItemId { get; set; }

    public CatalogItem CatalogItem { get; set; } = null!;

    public string Name { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public int Quantity { get; set; }

    public decimal Subtotal => Price * Quantity;
}
