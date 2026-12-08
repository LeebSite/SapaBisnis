using SapaBisnis.Domain.Common;

namespace SapaBisnis.Domain.Entities;

/// <summary>
/// Catatan internal agent tentang percakapan — hanya terlihat di inbox tim,
/// tidak pernah dikirim ke pelanggan (berbeda dengan Message arah keluar).
/// </summary>
public class ConversationNote : AuditableEntity
{
    public Guid ConversationId { get; set; }

    public Conversation Conversation { get; set; } = null!;

    public string Body { get; set; } = string.Empty;

    /// <summary>Id agent (AppUser) penulis catatan.</summary>
    public Guid? CreatedByUserId { get; set; }
}
