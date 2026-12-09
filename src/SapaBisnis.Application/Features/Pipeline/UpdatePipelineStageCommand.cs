using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Application.Features.Pipeline;

/// <summary>
/// Ganti label tahap pipeline — inilah yang membuat satu mesin pipeline
/// dipakai banyak jenis usaha tanpa ubah kode (Blueprint Bab 2): toko
/// online mengganti \"Lead\" menjadi \"Tanya\", futsal mengganti menjadi
/// \"Cek Slot\". Kartu dan riwayat pindah tetap terbaca karena riwayat
/// menyimpan nama tahap apa adanya saat pindah terjadi.
/// </summary>
public record UpdatePipelineStageCommand(Guid Id, string Name)
    : IRequest<Result<PipelineStageDto>>;

public class UpdatePipelineStageCommandValidator : AbstractValidator<UpdatePipelineStageCommand>
{
    public UpdatePipelineStageCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().WithMessage("Nama tahap wajib diisi.");
        RuleFor(x => x.Name).MaximumLength(50).WithMessage("Nama tahap maksimal 50 karakter.");
    }
}

public class UpdatePipelineStageCommandHandler
    : IRequestHandler<UpdatePipelineStageCommand, Result<PipelineStageDto>>
{
    private readonly IAppDbContext _db;

    public UpdatePipelineStageCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<PipelineStageDto>> Handle(
        UpdatePipelineStageCommand request, CancellationToken cancellationToken)
    {
        var stage = await _db.PipelineStages
            .FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);
        if (stage is null)
        {
            return Result<PipelineStageDto>.Failure(Error.NotFound("Tahap pipeline tidak ditemukan."));
        }

        stage.Name = request.Name.Trim();
        await _db.SaveChangesAsync(cancellationToken);

        var dealCount = await _db.Deals.CountAsync(d => d.PipelineStageId == stage.Id, cancellationToken);
        return Result<PipelineStageDto>.Success(PipelineStageDto.From(stage, dealCount));
    }
}
