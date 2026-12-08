using SapaBisnis.Domain.Common;

namespace SapaBisnis.Domain.Entities;

public enum ConversationStatus
{
    Open = 0,
    Pending = 1,
    Resolved = 2
}

/// <summary>
/// Satu percakapan = satu kontak. Status dan assign agent dirinci di Tahap 2.
/// </summary>
public class Conversation : AuditableEntity
{
    public Guid ContactId { get; set; }

    public Contact Contact { get; set; } = null!;

    public ConversationStatus Status { get; set; } = ConversationStatus.Open;

    public DateTimeOffset? LastMessageAt { get; set; }

    public ICollection<Message> Messages { get; set; } = new List<Message>();
}
