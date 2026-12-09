using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Application.Features.Pipeline;

/// <summary>
/// Hapus tahap pipeline. Tahap yang masih berisi kartu ditolak 409 —
/// kartu tidak boleh ikut hilang diam-diam (relasi tahap→deal memakai
/// Restrict di EF Core). Pindahkan dulu kartunya ke tahap lain, baru
/// hapus tahapnya.
/// </summary>
public record DeletePipelineStageCommand(Guid Id) : IRequest<Result>;

public class DeletePipelineStageCommandHandler : IRequestHandler<DeletePipelineStageCommand, Result>
{
    private readonly IAppDbContext _db;

    public DeletePipelineStageCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result> Handle(
        DeletePipelineStageCommand request, CancellationToken cancellationToken)
    {
        var stage = await _db.PipelineStages
            .FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);
        if (stage is null)
        {
            return Result.Failure(Error.NotFound("Tahap pipeline tidak ditemukan."));
        }

        if (await _db.Deals.AnyAsync(d => d.PipelineStageId == request.Id, cancellationToken))
        {
            return Result.Failure(Error.Conflict(
                "Tahap masih berisi kartu deal. Pindahkan dulu kartunya ke tahap lain."));
        }

        _db.PipelineStages.Remove(stage);
        await _db.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
