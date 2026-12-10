using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Inbox;

/// <summary>
/// DTO inbox Tahap 2. Status, arah, dan pengirim dikirim sebagai string
/// ("Open"/"Pending"/"Resolved", "In"/"Out", "Customer"/"Agent"/"Ai")
/// supaya mudah dibaca client web tanpa tabel enum.
/// </summary>
public record MessageDto(
    Guid Id,
    string Direction,
    string Sender,
    string Type,
    string Body,
    string Provider,
    Guid? SentByUserId,
    bool IsRead,
    DateTimeOffset SentAt,
    DateTimeOffset CreatedAt)
{
    public static MessageDto From(Message m) => new(
        m.Id, m.Direction.ToString(), m.Sender.ToString(), m.Type, m.Body,
        m.Provider, m.SentByUserId, m.IsRead, m.SentAt, m.CreatedAt);
}

public record ConversationLabelDto(Guid Id, string Label, DateTimeOffset CreatedAt, string? CreatedBy)
{
    public static ConversationLabelDto From(ConversationLabel l) => new(l.Id, l.Label, l.CreatedAt, l.CreatedBy);
}

public record ConversationNoteDto(
    Guid Id,
    string Body,
    Guid? CreatedByUserId,
    string? CreatedBy,
    DateTimeOffset CreatedAt)
{
    public static ConversationNoteDto From(ConversationNote n, IReadOnlyDictionary<Guid, string> agentNames)
    {
        var createdBy = n.CreatedByUserId is not null && agentNames.TryGetValue(n.CreatedByUserId.Value, out var name)
            ? name
            : n.CreatedBy;
        return new(n.Id, n.Body, n.CreatedByUserId, createdBy, n.CreatedAt);
    }
}

public record ConversationListDto(
    Guid Id,
    Guid ContactId,
    string? ContactName,
    string PhoneNumber,
    string Status,
    bool AiEnabled,
    Guid? AssignedAgentId,
    string? AssignedAgentName,
    DateTimeOffset? LastMessageAt,
    string? LastMessageBody,
    int UnreadCount,
    IReadOnlyList<string> Labels,
    DateTimeOffset CreatedAt);

public record ConversationDetailDto(
    Guid Id,
    Guid ContactId,
    string? ContactName,
    string PhoneNumber,
    string Status,
    bool AiEnabled,
    Guid? AssignedAgentId,
    string? AssignedAgentName,
    DateTimeOffset? LastMessageAt,
    DateTimeOffset CreatedAt,
    IReadOnlyList<string> Labels,
    IReadOnlyList<ConversationNoteDto> Notes,
    IReadOnlyList<MessageDto> Messages);

/// <summary>Pemetaan entity percakapan ke DTO, dipakai semua handler inbox.</summary>
public static class InboxMapper
{
    public static ConversationListDto ToListDto(
        Conversation c,
        Message? lastMessage,
        int unreadCount,
        IReadOnlyDictionary<Guid, string> agentNames) => new(
        c.Id,
        c.ContactId,
        c.Contact.Name,
        c.Contact.PhoneNumber,
        c.Status.ToString(),
        c.AiEnabled,
        c.AssignedAgentId,
        c.AssignedAgentId is not null && agentNames.TryGetValue(c.AssignedAgentId.Value, out var agentName)
            ? agentName
            : null,
        c.LastMessageAt,
        lastMessage?.Body,
        unreadCount,
        c.Labels.Select(l => l.Label).ToList(),
        c.CreatedAt);

    public static ConversationDetailDto ToDetailDto(
        Conversation c,
        IReadOnlyDictionary<Guid, string> agentNames) => new(
        c.Id,
        c.ContactId,
        c.Contact.Name,
        c.Contact.PhoneNumber,
        c.Status.ToString(),
        c.AiEnabled,
        c.AssignedAgentId,
        c.AssignedAgentId is not null && agentNames.TryGetValue(c.AssignedAgentId.Value, out var agentName)
            ? agentName
            : null,
        c.LastMessageAt,
        c.CreatedAt,
        c.Labels.Select(l => l.Label).ToList(),
        c.Notes.OrderByDescending(n => n.CreatedAt).Select(n => ConversationNoteDto.From(n, agentNames)).ToList(),
        c.Messages.OrderBy(m => m.SentAt).Select(MessageDto.From).ToList());

    /// <summary>Nama agent untuk sekumpulan Id pengguna (assign + penulis catatan).</summary>
    public static async Task<IReadOnlyDictionary<Guid, string>> LoadAgentNamesAsync(
        Microsoft.AspNetCore.Identity.UserManager<SapaBisnis.Domain.Identity.AppUser> users,
        IEnumerable<Guid?> userIds,
        CancellationToken cancellationToken)
    {
        var ids = userIds.Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        return await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions
            .ToDictionaryAsync(
                users.Users.Where(u => ids.Contains(u.Id)),
                u => u.Id,
                u => u.FullName,
                cancellationToken);
    }
}
