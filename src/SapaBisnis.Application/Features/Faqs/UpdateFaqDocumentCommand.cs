using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Faqs;

/// <summary>Ubah dokumen FAQ toko.</summary>
public record UpdateFaqDocumentCommand(
    Guid Id,
    string Question,
    string Answer,
    string? Keywords,
    bool IsActive) : IRequest<Result<FaqDocumentDto>>;

public class UpdateFaqDocumentCommandValidator : AbstractValidator<UpdateFaqDocumentCommand>
{
    public UpdateFaqDocumentCommandValidator()
    {
        RuleFor(x => x.Question).NotEmpty().WithMessage("Pertanyaan FAQ wajib diisi.");
        RuleFor(x => x.Question).MaximumLength(500).WithMessage("Pertanyaan FAQ maksimal 500 karakter.");
        RuleFor(x => x.Answer).NotEmpty().WithMessage("Jawaban FAQ wajib diisi.");
        RuleFor(x => x.Answer).MaximumLength(4000).WithMessage("Jawaban FAQ maksimal 4000 karakter.");
        RuleFor(x => x.Keywords).MaximumLength(500).WithMessage("Kata kunci FAQ maksimal 500 karakter.");
    }
}

public class UpdateFaqDocumentCommandHandler
    : IRequestHandler<UpdateFaqDocumentCommand, Result<FaqDocumentDto>>
{
    private readonly IAppDbContext _db;

    public UpdateFaqDocumentCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<FaqDocumentDto>> Handle(
        UpdateFaqDocumentCommand request, CancellationToken cancellationToken)
    {
        var faq = await _db.FaqDocuments
            .FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken);
        if (faq is null)
        {
            return Result<FaqDocumentDto>.Failure(Error.NotFound("FAQ tidak ditemukan."));
        }

        faq.Question = request.Question.Trim();
        faq.Answer = request.Answer.Trim();
        faq.Keywords = string.IsNullOrWhiteSpace(request.Keywords) ? null : request.Keywords.Trim();
        faq.IsActive = request.IsActive;

        await _db.SaveChangesAsync(cancellationToken);
        return Result<FaqDocumentDto>.Success(FaqDocumentDto.From(faq));
    }
}

/// <summary>Hapus dokumen FAQ (soft delete). AI tidak lagi memakai FAQ ini.</summary>
public record DeleteFaqDocumentCommand(Guid Id) : IRequest<Result>;

public class DeleteFaqDocumentCommandHandler
    : IRequestHandler<DeleteFaqDocumentCommand, Result>
{
    private readonly IAppDbContext _db;
    private readonly IDateTimeService _clock;

    public DeleteFaqDocumentCommandHandler(IAppDbContext db, IDateTimeService clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<Result> Handle(
        DeleteFaqDocumentCommand request, CancellationToken cancellationToken)
    {
        var faq = await _db.FaqDocuments
            .FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken);
        if (faq is null)
        {
            return Result.Failure(Error.NotFound("FAQ tidak ditemukan."));
        }

        faq.IsDeleted = true;
        faq.DeletedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
