using SapaBisnis.Domain.Common;

namespace SapaBisnis.Domain.Entities;

/// <summary>
/// Kontak pelanggan — satu baris per nomor WhatsApp.
/// Dibuat otomatis saat pesan masuk pertama kali, dilengkapi di Tahap 3.
/// </summary>
public class Contact : AuditableEntity
{
    /// <summary>Nomor WhatsApp ternormalisasi: hanya digit, tanpa "+" (mis. 6281234567890).</summary>
    public string PhoneNumber { get; set; } = string.Empty;

    public string? Name { get; set; }

    /// <summary>Sumber kontak pertama kali: "cloud" atau "evolution".</summary>
    public string Source { get; set; } = "cloud";

    /// <summary>Apakah kontak menyetujui broadcast (dipakai Tahap 6).</summary>
    public bool OptInBroadcast { get; set; }

    public DateTimeOffset? LastSeenAt { get; set; }

    public ICollection<Conversation> Conversations { get; set; } = new List<Conversation>();
}
