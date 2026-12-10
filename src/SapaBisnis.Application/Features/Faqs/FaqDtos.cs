using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Faqs;

/// <summary>DTO dokumen FAQ toko Tahap 6.</summary>
public record FaqDocumentDto(
    Guid Id,
    string Question,
    string Answer,
    string? Keywords,
    bool IsActive,
    DateTimeOffset CreatedAt)
{
    public static FaqDocumentDto From(FaqDocument f) => new(
        f.Id, f.Question, f.Answer, f.Keywords, f.IsActive, f.CreatedAt);
}
