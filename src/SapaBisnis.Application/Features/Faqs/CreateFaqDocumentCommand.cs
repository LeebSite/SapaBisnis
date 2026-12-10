using FluentValidation;
using MediatR;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Faqs;

/// <summary>
/// Tambah dokumen FAQ toko. Jawaban inilah yang dikirim AI apa adanya
/// bila pertanyaan pelanggan cocok — tulis jawaban seperti kamu membalas
/// pelanggan sendiri, singkat dan sopan.
/// </summary>
public record CreateFaqDocumentCommand(
    string Question,
    string Answer,
    string? Keywords,
    bool IsActive = true) : IRequest<Result<FaqDocumentDto>>;

public class CreateFaqDocumentCommandValidator : AbstractValidator<CreateFaqDocumentCommand>
{
    public CreateFaqDocumentCommandValidator()
    {
        RuleFor(x => x.Question).NotEmpty().WithMessage("Pertanyaan FAQ wajib diisi.");
        RuleFor(x => x.Question).MaximumLength(500).WithMessage("Pertanyaan FAQ maksimal 500 karakter.");
        RuleFor(x => x.Answer).NotEmpty().WithMessage("Jawaban FAQ wajib diisi.");
        RuleFor(x => x.Answer).MaximumLength(4000).WithMessage("Jawaban FAQ maksimal 4000 karakter.");
        RuleFor(x => x.Keywords).MaximumLength(500).WithMessage("Kata kunci FAQ maksimal 500 karakter.");
    }
}

public class CreateFaqDocumentCommandHandler
    : IRequestHandler<CreateFaqDocumentCommand, Result<FaqDocumentDto>>
{
    private readonly IAppDbContext _db;

    public CreateFaqDocumentCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<FaqDocumentDto>> Handle(
        CreateFaqDocumentCommand request, CancellationToken cancellationToken)
    {
        var faq = new FaqDocument
        {
            Question = request.Question.Trim(),
            Answer = request.Answer.Trim(),
            Keywords = string.IsNullOrWhiteSpace(request.Keywords) ? null : request.Keywords.Trim(),
            IsActive = request.IsActive
        };
        _db.FaqDocuments.Add(faq);
        await _db.SaveChangesAsync(cancellationToken);

        return Result<FaqDocumentDto>.Success(FaqDocumentDto.From(faq));
    }
}
