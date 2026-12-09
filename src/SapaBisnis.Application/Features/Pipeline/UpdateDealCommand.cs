using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Application.Features.Pipeline;

/// <summary>
/// Ubah judul, nilai, atau catatan kartu deal. Tahap dan posisi kartu
/// tidak diubah di sini — pindah tahap memakai MoveDealCommand supaya
/// riwayat pindahnya tercatat.
/// </summary>
public record UpdateDealCommand(
    Guid Id,
    string Title,
    decimal Value,
    string? Notes) : IRequest<Result<DealDto>>;

public class UpdateDealCommandValidator : AbstractValidator<UpdateDealCommand>
{
    public UpdateDealCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().WithMessage("Judul kartu wajib diisi.");
        RuleFor(x => x.Title).MaximumLength(200).WithMessage("Judul kartu maksimal 200 karakter.");
        RuleFor(x => x.Value).GreaterThanOrEqualTo(0).WithMessage("Nilai deal tidak boleh negatif.");
        RuleFor(x => x.Notes).MaximumLength(2000).WithMessage("Catatan maksimal 2000 karakter.");
    }
}

public class UpdateDealCommandHandler : IRequestHandler<UpdateDealCommand, Result<DealDto>>
{
    private readonly IAppDbContext _db;

    public UpdateDealCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<DealDto>> Handle(
        UpdateDealCommand request, CancellationToken cancellationToken)
    {
        var deal = await _db.Deals
            .Include(d => d.Contact)
            .Include(d => d.PipelineStage)
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);
        if (deal is null)
        {
            return Result<DealDto>.Failure(Error.NotFound("Kartu deal tidak ditemukan."));
        }

        deal.Title = request.Title.Trim();
        deal.Value = request.Value;
        deal.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        await _db.SaveChangesAsync(cancellationToken);

        return Result<DealDto>.Success(DealDto.From(deal));
    }
}
