using SapaBisnis.Domain.Common;

namespace SapaBisnis.Domain.Entities;

public enum ConversationStatus
{
    Open = 0,
    Pending = 1,
    Resolved = 2
}

/// <summary>
/// Satu percakapan = satu kontak. Status dan assign agent dirinci di Tahap 2:
/// AssignedAgentId menunjuk AppUser yang sedang menangani percakapan ini,
/// Labels dan Notes melengkapi pengelolaan inbox tim.
/// </summary>
public class Conversation : AuditableEntity
{
    public Guid ContactId { get; set; }

    public Contact Contact { get; set; } = null!;

    public ConversationStatus Status { get; set; } = ConversationStatus.Open;

    /// <summary>Agent (AppUser) yang sedang menangani percakapan ini. Null = belum di-assign.</summary>
    public Guid? AssignedAgentId { get; set; }

    public DateTimeOffset? AssignedAt { get; set; }

    public DateTimeOffset? LastMessageAt { get; set; }

    /// <summary>
    /// AI agent boleh membalas otomatis di percakapan ini (Tahap 6).
    /// Baru dibuat = true (alur blueprint: "AI lebih dulu, manusia selalu
    /// bisa mengambil alih"). Dimatikan otomatis saat AI handoff ke manusia;
    /// agent bisa menyalakannya lagi dari inbox.
    /// </summary>
    public bool AiEnabled { get; set; } = true;

    public ICollection<Message> Messages { get; set; } = new List<Message>();

    public ICollection<ConversationLabel> Labels { get; set; } = new List<ConversationLabel>();

    public ICollection<ConversationNote> Notes { get; set; } = new List<ConversationNote>();
}
