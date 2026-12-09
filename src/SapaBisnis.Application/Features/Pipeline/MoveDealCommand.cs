using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Pipeline;

/// <summary>
/// Pindah kartu deal ke tahap lain (atau susun ulang di tahap yang sama).
/// Inilah bukti selesai Tahap 3 (Blueprint Bab 8): \"Kartu berpindah
/// tahap dan tercatat riwayatnya\". Setiap pindah menambah satu baris
/// DealStageHistory (nama tahap asal dan tujuan ikut disimpan apa
/// adanya) dan dicatat siapa agent yang memindahkannya.
/// Position tujuan kosong berarti masuk paling bawah tahap itu; bila
/// diisi, kartu disisipkan di posisi itu dan kartu di bawahnya bergeser.
/// Semua perubahan posisi disimpan dalam satu SaveChanges (satu
/// transaksi) supaya papan tidak pernah setengah pindah.
/// </summary>
public record MoveDealCommand(
    Guid DealId,
    Guid ToPipelineStageId,
    int? Position) : IRequest<Result<DealDto>>;

public class MoveDealCommandValidator : AbstractValidator<MoveDealCommand>
{
    public MoveDealCommandValidator()
    {
        RuleFor(x => x.DealId).NotEmpty();
        RuleFor(x => x.ToPipelineStageId).NotEmpty();
        RuleFor(x => x.Position).GreaterThanOrEqualTo(0).When(x => x.Position is not null)
            .WithMessage("Posisi tidak boleh negatif.");
    }
}

public class MoveDealCommandHandler : IRequestHandler<MoveDealCommand, Result<DealDto>>
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeService _clock;

    public MoveDealCommandHandler(
        IAppDbContext db, ICurrentUserService currentUser, IDateTimeService clock)
    {
        _db = db;
        _currentUser = currentUser;
        _clock = clock;
    }

    public async Task<Result<DealDto>> Handle(
        MoveDealCommand request, CancellationToken cancellationToken)
    {
        var deal = await _db.Deals
            .Include(d => d.Contact)
            .Include(d => d.PipelineStage)
            .FirstOrDefaultAsync(d => d.Id == request.DealId, cancellationToken);
        if (deal is null)
        {
            return Result<DealDto>.Failure(Error.NotFound("Kartu deal tidak ditemukan."));
        }

        var toStage = await _db.PipelineStages
            .FirstOrDefaultAsync(s => s.Id == request.ToPipelineStageId, cancellationToken);
        if (toStage is null)
        {
            return Result<DealDto>.Failure(Error.NotFound("Tahap pipeline tujuan tidak ditemukan."));
        }

        var fromStageId = deal.PipelineStageId;
        var fromStageName = deal.PipelineStage.Name;
        var oldPosition = deal.Position;

        // Kartu di tahap asal di atas posisi lama tidak berubah; yang di
        // bawahnya naik satu untuk menutup celah.
        var diTahapAsal = await _db.Deals
            .Where(d => d.PipelineStageId == fromStageId && d.Id != deal.Id)
            .OrderBy(d => d.Position)
            .ToListAsync(cancellationToken);
        for (var i = 0; i < diTahapAsal.Count; i++)
        {
            diTahapAsal[i].Position = i;
        }

        // Sisipkan di tahap tujuan (tahap yang sama = daftar yang sudah
        // dirapatkan di atas, tanpa kartu ini).
        var diTahapTujuan = fromStageId == toStage.Id
            ? diTahapAsal
            : await _db.Deals
                .Where(d => d.PipelineStageId == toStage.Id)
                .OrderBy(d => d.Position)
                .ToListAsync(cancellationToken);

        var targetPosition = request.Position is null
            ? diTahapTujuan.Count
            : Math.Min(request.Position.Value, diTahapTujuan.Count);
        diTahapTujuan.Insert(targetPosition, deal);
        for (var i = 0; i < diTahapTujuan.Count; i++)
        {
            diTahapTujuan[i].Position = i;
        }

        var pindahTahap = fromStageId != toStage.Id;
        deal.PipelineStageId = toStage.Id;
        deal.PipelineStage = toStage;
        deal.Position = targetPosition;

        if (pindahTahap || oldPosition != targetPosition)
        {
            _db.DealStageHistories.Add(new DealStageHistory
            {
                DealId = deal.Id,
                FromPipelineStageId = fromStageId,
                FromStageName = fromStageName,
                ToPipelineStageId = toStage.Id,
                ToStageName = toStage.Name,
                MovedByUserId = _currentUser.UserId,
                CreatedAt = _clock.UtcNow
            });
        }

        await _db.SaveChangesAsync(cancellationToken);

        return Result<DealDto>.Success(DealDto.From(deal));
    }
}
