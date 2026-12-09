using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Pipeline;

/// <summary>
/// Tambah tahap pipeline (kolom kanban baru), mis. \"Follow-up\" untuk
/// toko online atau \"DP\" untuk futsal. SortOrder kosong berarti masuk
/// paling kanan (terbesar + 1). Nama tahap maksimal 50 karakter.
/// </summary>
public record CreatePipelineStageCommand(string Name, int? SortOrder)
    : IRequest<Result<PipelineStageDto>>;

public class CreatePipelineStageCommandValidator : AbstractValidator<CreatePipelineStageCommand>
{
    public CreatePipelineStageCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Nama tahap wajib diisi.");
        RuleFor(x => x.Name).MaximumLength(50).WithMessage("Nama tahap maksimal 50 karakter.");
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0).When(x => x.SortOrder is not null)
            .WithMessage("Urutan tahap tidak boleh negatif.");
    }
}

public class CreatePipelineStageCommandHandler
    : IRequestHandler<CreatePipelineStageCommand, Result<PipelineStageDto>>
{
    private readonly IAppDbContext _db;

    public CreatePipelineStageCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<PipelineStageDto>> Handle(
        CreatePipelineStageCommand request, CancellationToken cancellationToken)
    {
        var sortOrder = request.SortOrder
            ?? (await _db.PipelineStages.MaxAsync(s => (int?)s.SortOrder, cancellationToken) is { } max
                ? max + 1
                : 0);

        var stage = new PipelineStage
        {
            Name = request.Name.Trim(),
            SortOrder = sortOrder
        };
        _db.PipelineStages.Add(stage);
        await _db.SaveChangesAsync(cancellationToken);

        return Result<PipelineStageDto>.Success(PipelineStageDto.From(stage));
    }
}
