using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Pipeline;

/// <summary>
/// Buat kartu deal di satu tahap pipeline untuk satu kontak, mis.
/// \"Order 2 kaos polos — Budi\" di tahap Order senilai Rp150.000.
/// Kartu baru masuk paling bawah tahap itu (Position terbesar + 1) dan
/// langsung tercatat satu baris riwayat (From = null) supaya riwayat
/// kartu lengkap sejak dibuat.
/// </summary>
public record CreateDealCommand(
    Guid ContactId,
    Guid PipelineStageId,
    string Title,
    decimal Value,
    string? Notes) : IRequest<Result<DealDto>>;

public class CreateDealCommandValidator : AbstractValidator<CreateDealCommand>
{
    public CreateDealCommandValidator()
    {
        RuleFor(x => x.ContactId).NotEmpty();
        RuleFor(x => x.PipelineStageId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().WithMessage("Judul kartu wajib diisi.");
        RuleFor(x => x.Title).MaximumLength(200).WithMessage("Judul kartu maksimal 200 karakter.");
        RuleFor(x => x.Value).GreaterThanOrEqualTo(0).WithMessage("Nilai deal tidak boleh negatif.");
        RuleFor(x => x.Notes).MaximumLength(2000).WithMessage("Catatan maksimal 2000 karakter.");
    }
}

public class CreateDealCommandHandler : IRequestHandler<CreateDealCommand, Result<DealDto>>
{
    private readonly IAppDbContext _db;
    private readonly IDateTimeService _clock;

    public CreateDealCommandHandler(IAppDbContext db, IDateTimeService clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<Result<DealDto>> Handle(
        CreateDealCommand request, CancellationToken cancellationToken)
    {
        var contact = await _db.Contacts
            .FirstOrDefaultAsync(c => c.Id == request.ContactId, cancellationToken);
        if (contact is null)
        {
            return Result<DealDto>.Failure(Error.NotFound("Kontak tidak ditemukan."));
        }

        var stage = await _db.PipelineStages
            .FirstOrDefaultAsync(s => s.Id == request.PipelineStageId, cancellationToken);
        if (stage is null)
        {
            return Result<DealDto>.Failure(Error.NotFound("Tahap pipeline tidak ditemukan."));
        }

        var position = await _db.Deals
            .Where(d => d.PipelineStageId == request.PipelineStageId)
            .MaxAsync(d => (int?)d.Position, cancellationToken) is { } max
            ? max + 1
            : 0;

        var deal = new Deal
        {
            ContactId = request.ContactId,
            PipelineStageId = request.PipelineStageId,
            Title = request.Title.Trim(),
            Value = request.Value,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            Position = position
        };
        _db.Deals.Add(deal);
        _db.DealStageHistories.Add(new DealStageHistory
        {
            Deal = deal,
            FromPipelineStageId = null,
            FromStageName = null,
            ToPipelineStageId = stage.Id,
            ToStageName = stage.Name,
            CreatedAt = _clock.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);

        deal.Contact = contact;
        deal.PipelineStage = stage;
        return Result<DealDto>.Success(DealDto.From(deal));
    }
}
