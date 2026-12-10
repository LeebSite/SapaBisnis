using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Templates;

/// <summary>DTO template pesan Tahap 6.</summary>
public record MessageTemplateDto(
    Guid Id,
    string Name,
    string Category,
    string Body,
    string Language,
    string? MetaTemplateName,
    bool IsActive,
    DateTimeOffset CreatedAt)
{
    public static MessageTemplateDto From(MessageTemplate t) => new(
        t.Id, t.Name, t.Category, t.Body, t.Language,
        t.MetaTemplateName, t.IsActive, t.CreatedAt);
}

/// <summary>
/// Render isi template: ganti placeholder dengan data kontak.
/// {{nama}} = nama kontak (atau "Pelanggan" bila kosong),
/// {{nomor}} = nomor WhatsApp kontak. Placeholder lain dibiarkan apa adanya
/// supaya template yang salah ketik terlihat, bukan hilang diam-diam.
/// </summary>
public static class TemplateRenderer
{
    public static string Render(string body, string? contactName, string phoneNumber)
    {
        var nama = string.IsNullOrWhiteSpace(contactName) ? "Pelanggan" : contactName.Trim();
        return body
            .Replace("{{nama}}", nama, StringComparison.OrdinalIgnoreCase)
            .Replace("{{nomor}}", phoneNumber, StringComparison.OrdinalIgnoreCase);
    }
}
