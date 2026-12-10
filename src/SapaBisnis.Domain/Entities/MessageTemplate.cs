using SapaBisnis.Domain.Common;

namespace SapaBisnis.Domain.Entities;

/// <summary>
/// Template pesan (Blueprint Bab 7, Tahap 6): isi pesan yang bisa dipakai
/// ulang untuk broadcast dan balasan cepat. Placeholder yang didukung:
/// {{nama}} (nama kontak, atau "Pelanggan" bila kosong) dan {{nomor}}
/// (nomor WhatsApp kontak). `MetaTemplateName` diisi bila template ini
/// sudah disetujui Meta untuk pesan template resmi (di luar jendela 24 jam);
/// pengiriman v1 memakai isi Body sebagai pesan teks biasa.
/// </summary>
public class MessageTemplate : AuditableEntity
{
    /// <summary>Nama template, unik — mis. "Promo Akhir Pekan".</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Kategori: "marketing" (promo) atau "utility" (info/order).</summary>
    public string Category { get; set; } = "utility";

    /// <summary>Isi pesan, boleh memakai placeholder {{nama}} dan {{nomor}}.</summary>
    public string Body { get; set; } = string.Empty;

    /// <summary>Bahasa template, mis. "id".</summary>
    public string Language { get; set; } = "id";

    /// <summary>Nama template yang disetujui Meta, bila ada. Kosong = kirim sebagai teks biasa.</summary>
    public string? MetaTemplateName { get; set; }

    /// <summary>False = template tidak muncul di pilihan broadcast.</summary>
    public bool IsActive { get; set; } = true;

    public ICollection<Broadcast> Broadcasts { get; set; } = new List<Broadcast>();
}
