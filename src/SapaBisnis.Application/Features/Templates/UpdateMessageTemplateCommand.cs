using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Templates;

/// <summary>
/// Ubah template pesan. Nama baru tetap harus unik. Template yang sudah
/// dipakai broadcast tidak ikut berubah — broadcast menyimpan isi pesan
/// yang sudah di-render per kontak.
/// </summary>
public record UpdateMessageTemplateCommand(
    Guid Id,
    string Name,
    string Category,
    string Body,
    string Language,
    string? MetaTemplateName,
    bool IsActive) : IRequest<Result<MessageTemplateDto>>;

public class UpdateMessageTemplateCommandValidator : AbstractValidator<UpdateMessageTemplateCommand>
{
    public UpdateMessageTemplateCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Nama template wajib diisi.");
        RuleFor(x => x.Name).MaximumLength(100).WithMessage("Nama template maksimal 100 karakter.");
        RuleFor(x => x.Category).NotEmpty().WithMessage("Kategori template wajib diisi.");
        RuleFor(x => x.Category).Must(c => c.Trim().ToLowerInvariant() is "marketing" or "utility")
            .WithMessage("Kategori template harus \"marketing\" atau \"utility\".");
        RuleFor(x => x.Body).NotEmpty().WithMessage("Isi template wajib diisi.");
        RuleFor(x => x.Body).MaximumLength(4000).WithMessage("Isi template maksimal 4000 karakter.");
        RuleFor(x => x.Language).NotEmpty().WithMessage("Bahasa template wajib diisi.");
        RuleFor(x => x.Language).MaximumLength(10).WithMessage("Bahasa template maksimal 10 karakter.");
        RuleFor(x => x.MetaTemplateName).MaximumLength(100)
            .WithMessage("Nama template Meta maksimal 100 karakter.");
    }
}

public class UpdateMessageTemplateCommandHandler
    : IRequestHandler<UpdateMessageTemplateCommand, Result<MessageTemplateDto>>
{
    private readonly IAppDbContext _db;

    public UpdateMessageTemplateCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<MessageTemplateDto>> Handle(
        UpdateMessageTemplateCommand request, CancellationToken cancellationToken)
    {
        var template = await _db.MessageTemplates
            .FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);
        if (template is null)
        {
            return Result<MessageTemplateDto>.Failure(Error.NotFound("Template tidak ditemukan."));
        }

        var name = request.Name.Trim();
        if (name != template.Name
            && await _db.MessageTemplates.AnyAsync(t => t.Name == name, cancellationToken))
        {
            return Result<MessageTemplateDto>.Failure(Error.Conflict($"Template \"{name}\" sudah ada."));
        }

        template.Name = name;
        template.Category = request.Category.Trim().ToLowerInvariant();
        template.Body = request.Body.Trim();
        template.Language = request.Language.Trim().ToLowerInvariant();
        template.MetaTemplateName = string.IsNullOrWhiteSpace(request.MetaTemplateName)
            ? null
            : request.MetaTemplateName.Trim();
        template.IsActive = request.IsActive;

        await _db.SaveChangesAsync(cancellationToken);
        return Result<MessageTemplateDto>.Success(MessageTemplateDto.From(template));
    }
}

/// <summary>Hapus template pesan (soft delete). Broadcast lama tetap tersimpan.</summary>
public record DeleteMessageTemplateCommand(Guid Id) : IRequest<Result>;

public class DeleteMessageTemplateCommandHandler
    : IRequestHandler<DeleteMessageTemplateCommand, Result>
{
    private readonly IAppDbContext _db;
    private readonly IDateTimeService _clock;

    public DeleteMessageTemplateCommandHandler(IAppDbContext db, IDateTimeService clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<Result> Handle(
        DeleteMessageTemplateCommand request, CancellationToken cancellationToken)
    {
        var template = await _db.MessageTemplates
            .FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);
        if (template is null)
        {
            return Result.Failure(Error.NotFound("Template tidak ditemukan."));
        }

        // Template yang masih dipakai broadcast draft tidak boleh dihapus —
        // riwayat broadcast harus tetap bisa menampilkan template asalnya.
        var dipakai = await _db.Broadcasts.AnyAsync(
            b => b.MessageTemplateId == template.Id && b.Status == BroadcastStatus.Draft,
            cancellationToken);
        if (dipakai)
        {
            return Result.Failure(Error.Conflict(
                "Template masih dipakai broadcast draft. Batalkan dulu broadcast-nya."));
        }

        template.IsDeleted = true;
        template.DeletedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
