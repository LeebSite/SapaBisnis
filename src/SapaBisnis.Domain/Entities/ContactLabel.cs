using SapaBisnis.Domain.Common;

namespace SapaBisnis.Domain.Entities;

/// <summary>
/// Label pada kontak, mis. "vip", "reseller", "pelanggan-tetap".
/// Satu label = satu baris; label yang sama tidak boleh ganda dalam
/// satu kontak (dicegah handler Tahap 3 + index unik).
/// Berbeda dengan ConversationLabel (Tahap 2) yang menempel di
/// percakapan: label kontak menempel di orangnya, jadi tetap ada
/// walau percakapan lama sudah Resolved.
/// </summary>
public class ContactLabel : AuditableEntity
{
    public Guid ContactId { get; set; }

    public Contact Contact { get; set; } = null!;

    public string Label { get; set; } = string.Empty;
}
