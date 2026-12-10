using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Common.Options;
using SapaBisnis.Application.Features.Templates;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Broadcasts;

/// <summary>
/// Buat broadcast dari satu template aktif. Target = kontak yang opt-in
/// broadcast (`Contact.OptInBroadcast`), boleh disaring per label kontak.
/// Isi pesan di-render per kontak saat broadcast dibuat (placeholder
/// {{nama}}/{{nomor}} diganti), supaya pengiriman nanti tinggal kirim.
/// Broadcast dibuat sebagai Draft — pengiriman dimulai lewat /send.
/// </summary>
public record CreateBroadcastCommand(
    Guid MessageTemplateId,
    string? TargetLabel) : IRequest<Result<BroadcastDto>>;

public class CreateBroadcastCommandValidator : AbstractValidator<CreateBroadcastCommand>
{
    public CreateBroadcastCommandValidator()
    {
        RuleFor(x => x.TargetLabel).MaximumLength(100)
            .WithMessage("Label target maksimal 100 karakter.");
    }
}

public class CreateBroadcastCommandHandler
    : IRequestHandler<CreateBroadcastCommand, Result<BroadcastDto>>
{
    private readonly IAppDbContext _db;
    private readonly BroadcastOptions _options;

    public CreateBroadcastCommandHandler(IAppDbContext db, IOptions<BroadcastOptions> options)
    {
        _db = db;
        _options = options.Value;
    }

    public async Task<Result<BroadcastDto>> Handle(
        CreateBroadcastCommand request, CancellationToken cancellationToken)
    {
        var template = await _db.MessageTemplates
            .FirstOrDefaultAsync(t => t.Id == request.MessageTemplateId, cancellationToken);
        if (template is null)
        {
            return Result<BroadcastDto>.Failure(Error.NotFound("Template tidak ditemukan."));
        }

        if (!template.IsActive)
        {
            return Result<BroadcastDto>.Failure(Error.Validation(
                "Template tidak aktif. Aktifkan dulu template-nya sebelum dipakai broadcast."));
        }

        var targetLabel = string.IsNullOrWhiteSpace(request.TargetLabel)
            ? null
            : request.TargetLabel.Trim();
        var labelLower = targetLabel?.ToLower();

        var contactsQuery = _db.Contacts
            .Include(c => c.Labels)
            .Where(c => c.OptInBroadcast);
        if (labelLower is not null)
        {
            contactsQuery = contactsQuery.Where(c => c.Labels.Any(l => l.Label.ToLower() == labelLower));
        }

        var targets = await contactsQuery
            .OrderBy(c => c.CreatedAt)
            .ToListAsync(cancellationToken);

        if (targets.Count == 0)
        {
            return Result<BroadcastDto>.Failure(Error.Validation(
                targetLabel is null
                    ? "Tidak ada kontak yang opt-in broadcast."
                    : $"Tidak ada kontak opt-in dengan label \"{targetLabel}\"."));
        }

        if (targets.Count > _options.MaxRecipientsPerBroadcast)
        {
            return Result<BroadcastDto>.Failure(Error.Validation(
                $"Target broadcast ({targets.Count} kontak) melebihi batas " +
                $"{_options.MaxRecipientsPerBroadcast} penerima. Persempit dengan label target."));
        }

        var broadcast = new Broadcast
        {
            MessageTemplateId = template.Id,
            Status = BroadcastStatus.Draft,
            TargetLabel = targetLabel,
            TotalRecipients = targets.Count
        };
        _db.Broadcasts.Add(broadcast);

        foreach (var contact in targets)
        {
            _db.BroadcastRecipients.Add(new BroadcastRecipient
            {
                Broadcast = broadcast,
                ContactId = contact.Id,
                RenderedBody = TemplateRenderer.Render(template.Body, contact.Name, contact.PhoneNumber),
                Status = BroadcastRecipientStatus.Queued
            });
        }

        await _db.SaveChangesAsync(cancellationToken);

        return Result<BroadcastDto>.Success(BroadcastDto.From(broadcast));
    }
}
