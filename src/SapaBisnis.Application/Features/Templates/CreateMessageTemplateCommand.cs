using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Templates;

/// <summary>
/// Tambah template pesan baru. Nama harus unik — dua template dengan nama
/// yang sama membingungkan saat memilih template untuk broadcast.
/// </summary>
public record CreateMessageTemplateCommand(
    string Name,
    string Category,
    string Body,
    string Language,
    string? MetaTemplateName,
    bool IsActive = true) : IRequest<Result<MessageTemplateDto>>;

public class CreateMessageTemplateCommandValidator : AbstractValidator<CreateMessageTemplateCommand>
{
    public CreateMessageTemplateCommandValidator()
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

public class CreateMessageTemplateCommandHandler
    : IRequestHandler<CreateMessageTemplateCommand, Result<MessageTemplateDto>>
{
    private readonly IAppDbContext _db;

    public CreateMessageTemplateCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<MessageTemplateDto>> Handle(
        CreateMessageTemplateCommand request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (await _db.MessageTemplates.AnyAsync(t => t.Name == name, cancellationToken))
        {
            return Result<MessageTemplateDto>.Failure(Error.Conflict($"Template \"{name}\" sudah ada."));
        }

        var template = new MessageTemplate
        {
            Name = name,
            Category = request.Category.Trim().ToLowerInvariant(),
            Body = request.Body.Trim(),
            Language = request.Language.Trim().ToLowerInvariant(),
            MetaTemplateName = string.IsNullOrWhiteSpace(request.MetaTemplateName)
                ? null
                : request.MetaTemplateName.Trim(),
            IsActive = request.IsActive
        };
        _db.MessageTemplates.Add(template);
        await _db.SaveChangesAsync(cancellationToken);

        return Result<MessageTemplateDto>.Success(MessageTemplateDto.From(template));
    }
}
