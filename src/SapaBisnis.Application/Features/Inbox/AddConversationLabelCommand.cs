using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Inbox;

/// <summary>
/// Tambah label ke percakapan, mis. "vip" atau "komplain".
/// Label disimpan apa adanya setelah di-trim; label yang sama (tanpa
/// memperhatikan huruf besar-kecil) tidak boleh ganda di satu percakapan.
/// </summary>
public record AddConversationLabelCommand(Guid ConversationId, string Label) : IRequest<Result<ConversationLabelDto>>;

public class AddConversationLabelCommandValidator : AbstractValidator<AddConversationLabelCommand>
{
    public AddConversationLabelCommandValidator()
    {
        RuleFor(x => x.Label).NotEmpty().WithMessage("Label wajib diisi.");
        RuleFor(x => x.Label).MaximumLength(50).WithMessage("Label maksimal 50 karakter.");
    }
}

public class AddConversationLabelCommandHandler
    : IRequestHandler<AddConversationLabelCommand, Result<ConversationLabelDto>>
{
    private readonly IAppDbContext _db;

    public AddConversationLabelCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<ConversationLabelDto>> Handle(
        AddConversationLabelCommand request, CancellationToken cancellationToken)
    {
        var conversation = await _db.Conversations
            .Include(c => c.Labels)
            .FirstOrDefaultAsync(c => c.Id == request.ConversationId, cancellationToken);
        if (conversation is null)
        {
            return Result<ConversationLabelDto>.Failure(Error.NotFound("Percakapan tidak ditemukan."));
        }

        var label = request.Label.Trim();
        if (conversation.Labels.Any(l => string.Equals(l.Label, label, StringComparison.OrdinalIgnoreCase)))
        {
            return Result<ConversationLabelDto>.Failure(Error.Conflict("Label sudah ada di percakapan ini."));
        }

        var entity = new ConversationLabel { ConversationId = conversation.Id, Label = label };
        _db.ConversationLabels.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        return Result<ConversationLabelDto>.Success(ConversationLabelDto.From(entity));
    }
}
