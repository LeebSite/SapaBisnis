using SapaBisnis.Application.Features.Inbox;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Contacts;

/// <summary>
/// DTO kontak Tahap 3 (Blueprint Bab 7): nama, nomor WhatsApp unik,
/// label, sumber, dan opt-in broadcast — dilengkapi jumlah percakapan
/// dan jumlah kartu deal supaya daftar kontak langsung berguna.
/// </summary>
public record ContactDto(
    Guid Id,
    string PhoneNumber,
    string? Name,
    string Source,
    bool OptInBroadcast,
    IReadOnlyList<string> Labels,
    DateTimeOffset? LastSeenAt,
    int ConversationCount,
    int DealCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt)
{
    public static ContactDto From(Contact c, int conversationCount = 0, int dealCount = 0) => new(
        c.Id, c.PhoneNumber, c.Name, c.Source, c.OptInBroadcast,
        c.Labels.Select(l => l.Label).ToList(),
        c.LastSeenAt, conversationCount, dealCount, c.CreatedAt, c.UpdatedAt);
}

/// <summary>Satu percakapan milik kontak, untuk riwayat chat per kontak.</summary>
public record ContactConversationDto(
    Guid Id,
    string Status,
    Guid? AssignedAgentId,
    string? AssignedAgentName,
    DateTimeOffset? LastMessageAt,
    IReadOnlyList<MessageDto> Messages);

/// <summary>Satu kartu deal milik kontak (ringkasan, tanpa riwayat pindah).</summary>
public record ContactDealDto(
    Guid Id,
    string Title,
    Guid PipelineStageId,
    string StageName,
    decimal Value,
    int Position,
    DateTimeOffset CreatedAt);

/// <summary>
/// Detail kontak + riwayat chat per kontak (semua percakapan beserta
/// pesannya, terbaru dulu) + kartu deal-nya (urut tahap lalu posisi).
/// </summary>
public record ContactDetailDto(
    ContactDto Contact,
    IReadOnlyList<ContactConversationDto> Conversations,
    IReadOnlyList<ContactDealDto> Deals);

/// <summary>Pemetaan entity kontak ke DTO + pembersih label, dipakai semua handler kontak.</summary>
public static class ContactMapper
{
    /// <summary>
    /// Rapikan daftar label: trim, buang yang kosong, dan buang duplikat
    /// tanpa memperhatikan huruf besar-kecil (yang pertama menang).
    /// Batas 50 karakter per label dijaga validator, bukan di sini.
    /// </summary>
    public static IReadOnlyList<string> BersihkanLabels(IEnumerable<string>? labels)
    {
        if (labels is null)
        {
            return [];
        }

        var hasil = new List<string>();
        foreach (var label in labels)
        {
            var bersih = label?.Trim();
            if (string.IsNullOrEmpty(bersih))
            {
                continue;
            }
            if (!hasil.Any(h => string.Equals(h, bersih, StringComparison.OrdinalIgnoreCase)))
            {
                hasil.Add(bersih);
            }
        }
        return hasil;
    }

    public static ContactDetailDto ToDetailDto(
        Contact c,
        IReadOnlyDictionary<Guid, string> agentNames) => new(
        ContactDto.From(c, c.Conversations.Count, c.Deals.Count),
        c.Conversations
            .OrderByDescending(conv => conv.LastMessageAt ?? conv.CreatedAt)
            .Select(conv => new ContactConversationDto(
                conv.Id,
                conv.Status.ToString(),
                conv.AssignedAgentId,
                conv.AssignedAgentId is not null && agentNames.TryGetValue(conv.AssignedAgentId.Value, out var agentName)
                    ? agentName
                    : null,
                conv.LastMessageAt,
                conv.Messages.OrderBy(m => m.SentAt).Select(MessageDto.From).ToList()))
            .ToList(),
        c.Deals
            .OrderBy(d => d.PipelineStage.SortOrder)
            .ThenBy(d => d.Position)
            .Select(d => new ContactDealDto(
                d.Id, d.Title, d.PipelineStageId, d.PipelineStage.Name,
                d.Value, d.Position, d.CreatedAt))
            .ToList());
}
