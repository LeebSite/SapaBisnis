using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Application.Features.Pipeline;

/// <summary>
/// Papan kanban lengkap: semua tahap urut SortOrder, masing-masing
/// dengan kartu-kartunya urut Position. Dipakai halaman /pipeline.
/// </summary>
public record GetPipelineBoardQuery : IRequest<Result<PipelineBoardDto>>;

public class GetPipelineBoardQueryHandler : IRequestHandler<GetPipelineBoardQuery, Result<PipelineBoardDto>>
{
    private readonly IAppDbContext _db;

    public GetPipelineBoardQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<PipelineBoardDto>> Handle(
        GetPipelineBoardQuery request, CancellationToken cancellationToken)
    {
        var stages = await _db.PipelineStages
            .OrderBy(s => s.SortOrder)
            .ToListAsync(cancellationToken);
        var deals = await _db.Deals
            .Include(d => d.Contact)
            .Include(d => d.PipelineStage)
            .OrderBy(d => d.Position)
            .ToListAsync(cancellationToken);

        var columns = stages.Select(s => new PipelineColumnDto(
            PipelineStageDto.From(s, deals.Count(d => d.PipelineStageId == s.Id)),
            deals.Where(d => d.PipelineStageId == s.Id).Select(DealDto.From).ToList()))
            .ToList();

        return Result<PipelineBoardDto>.Success(new PipelineBoardDto(columns));
    }
}

/// <summary>
/// Detail satu kartu deal + riwayat pindah tahapnya, terbaru dulu.
/// </summary>
public record GetDealQuery(Guid DealId) : IRequest<Result<DealDetailDto>>;

public class GetDealQueryHandler : IRequestHandler<GetDealQuery, Result<DealDetailDto>>
{
    private readonly IAppDbContext _db;

    public GetDealQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<DealDetailDto>> Handle(
        GetDealQuery request, CancellationToken cancellationToken)
    {
        var deal = await _db.Deals
            .Include(d => d.Contact)
            .Include(d => d.PipelineStage)
            .Include(d => d.History)
            .FirstOrDefaultAsync(d => d.Id == request.DealId, cancellationToken);
        if (deal is null)
        {
            return Result<DealDetailDto>.Failure(Error.NotFound("Kartu deal tidak ditemukan."));
        }

        var history = deal.History
            .OrderByDescending(h => h.CreatedAt)
            .Select(DealHistoryDto.From)
            .ToList();
        return Result<DealDetailDto>.Success(new DealDetailDto(DealDto.From(deal), history));
    }
}
