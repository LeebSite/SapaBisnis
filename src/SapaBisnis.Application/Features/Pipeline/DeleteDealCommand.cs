using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Application.Features.Pipeline;

/// <summary>
/// Hapus kartu deal. Riwayat pindah tahap ikut terhapus (cascade) karena
/// riwayat itu milik kartu tersebut. Kartu yang sudah terikat order
/// (Tahap 4) tidak boleh dihapus bila ordernya masih aktif — aturan itu
/// ditambahkan di Tahap 4.
/// </summary>
public record DeleteDealCommand(Guid Id) : IRequest<Result>;

public class DeleteDealCommandHandler : IRequestHandler<DeleteDealCommand, Result>
{
    private readonly IAppDbContext _db;

    public DeleteDealCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result> Handle(
        DeleteDealCommand request, CancellationToken cancellationToken)
    {
        var deal = await _db.Deals
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);
        if (deal is null)
        {
            return Result.Failure(Error.NotFound("Kartu deal tidak ditemukan."));
        }

        _db.Deals.Remove(deal);
        await _db.SaveChangesAsync(cancellationToken);

        // Rapatkan posisi kartu yang tersisa di tahap itu.
        var tersisa = await _db.Deals
            .Where(d => d.PipelineStageId == deal.PipelineStageId)
            .OrderBy(d => d.Position)
            .ToListAsync(cancellationToken);
        for (var i = 0; i < tersisa.Count; i++)
        {
            tersisa[i].Position = i;
        }
        await _db.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
