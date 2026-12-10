using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Broadcasts;

/// <summary>DTO satu penerima broadcast: kontak + hasil kirim per kontak.</summary>
public record BroadcastRecipientDto(
    Guid Id,
    Guid ContactId,
    string? ContactName,
    string PhoneNumber,
    string RenderedBody,
    string Status,
    string? ErrorMessage,
    DateTimeOffset? SentAt)
{
    public static BroadcastRecipientDto From(BroadcastRecipient r) => new(
        r.Id, r.ContactId, r.Contact.Name, r.Contact.PhoneNumber,
        r.RenderedBody, r.Status.ToString(), r.ErrorMessage, r.SentAt);
}

/// <summary>
/// DTO broadcast. `Recipients` hanya diisi pada detail — daftar broadcast
/// tidak memuat seluruh penerima supaya respons tetap ringan.
/// </summary>
public record BroadcastDto(
    Guid Id,
    Guid MessageTemplateId,
    string TemplateName,
    string Status,
    string? TargetLabel,
    int TotalRecipients,
    int SentCount,
    int FailedCount,
    DateTimeOffset? SentAt,
    DateTimeOffset CreatedAt,
    IReadOnlyList<BroadcastRecipientDto>? Recipients = null)
{
    public static BroadcastDto From(Broadcast b, IReadOnlyList<BroadcastRecipientDto>? recipients = null) => new(
        b.Id, b.MessageTemplateId, b.MessageTemplate.Name, b.Status.ToString(),
        b.TargetLabel, b.TotalRecipients, b.SentCount, b.FailedCount,
        b.SentAt, b.CreatedAt, recipients);
}
