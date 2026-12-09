using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Application.Features.Pipeline;

/// <summary>
/// Susun ulang urutan kolom kanban: kirim daftar id tahap dalam urutan
/// yang diinginkan (paling kiri dulu). Daftar harus berisi tepat semua
/// tahap yang ada — tidak boleh ada yang tertinggal atau id asing —
/// supaya tidak ada kolom yang hilang diam-diam dari papan.
/// </summary>
public record ReorderPipelineStagesCommand(IReadOnlyList<Guid> StageIds)
    : IRequest<Result<IReadOnlyList<PipelineStageDto>>>;

public class ReorderPipelineStagesCommandValidator : AbstractValidator<ReorderPipelineStagesCommand>
{
    public ReorderPipelineStagesCommandValidator()
    {
        RuleFor(x => x.StageIds).NotEmpty().WithMessage("Daftar tahap wajib diisi.");
        RuleFor(x => x.StageIds)
            .Must(ids => ids.Distinct().Count() == ids.Count)
            .WithMessage("Daftar tahap tidak boleh berisi id yang sama dua kali.");
    }
}

public class ReorderPipelineStagesCommandHandler
    : IRequestHandler<ReorderPipelineStagesCommand, Result<IReadOnlyList<PipelineStageDto>>>
{
    private readonly IAppDbContext _db;

    public ReorderPipelineStagesCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<IReadOnlyList<PipelineStageDto>>> Handle(
        ReorderPipelineStagesCommand request, CancellationToken cancellationToken)
    {
        var stages = await _db.PipelineStages.ToListAsync(cancellationToken);
        var existingIds = stages.Select(s => s.Id).ToHashSet();

        if (!existingIds.SetEquals(request.StageIds))
        {
            return Result<IReadOnlyList<PipelineStageDto>>.Failure(Error.Validation(
                "Daftar tahap harus berisi tepat semua tahap yang ada, tanpa id asing."));
        }

        var order = request.StageIds
            .Select((id, index) => (id, index))
            .ToDictionary(x => x.id, x => x.index);
        foreach (var stage in stages)
        {
            stage.SortOrder = order[stage.Id];
        }
        await _db.SaveChangesAsync(cancellationToken);

        var counts = await _db.Deals
            .GroupBy(d => d.PipelineStageId)
            .Select(g => new { StageId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.StageId, x => x.Count, cancellationToken);

        var result = stages
            .OrderBy(s => s.SortOrder)
            .Select(s => PipelineStageDto.From(s, counts.TryGetValue(s.Id, out var c) ? c : 0))
            .ToList();
        return Result<IReadOnlyList<PipelineStageDto>>.Success(result);
    }
}
