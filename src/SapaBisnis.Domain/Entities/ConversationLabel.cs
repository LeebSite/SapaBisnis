using SapaBisnis.Domain.Common;

namespace SapaBisnis.Domain.Entities;

/// <summary>
/// Label pada percakapan, mis. "vip", "komplain", "butuh-follow-up".
/// Satu label = satu baris; label yang sama tidak boleh ganda dalam
/// satu percakapan (dicegah handler Tahap 2 + index unik).
/// </summary>
public class ConversationLabel : AuditableEntity
{
    public Guid ConversationId { get; set; }

    public Conversation Conversation { get; set; } = null!;

    public string Label { get; set; } = string.Empty;
}
