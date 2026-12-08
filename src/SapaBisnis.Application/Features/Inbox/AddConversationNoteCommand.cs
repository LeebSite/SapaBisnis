using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Inbox;

/// <summary>
/// Catatan internal agent tentang percakapan. Catatan hanya tersimpan di
/// database dan tampil di inbox tim — tidak pernah dikirim ke pelanggan.
/// Penulisnya dicatat lewat CreatedByUserId (dan CreatedBy dari audit).
/// </summary>
public record AddConversationNoteCommand(Guid ConversationId, string Body) : IRequest<Result<ConversationNoteDto>>;

public class AddConversationNoteCommandValidator : AbstractValidator<AddConversationNoteCommand>
{
    public AddConversationNoteCommandValidator()
    {
        RuleFor(x => x.Body).NotEmpty().WithMessage("Isi catatan wajib diisi.");
        RuleFor(x => x.Body).MaximumLength(2000).WithMessage("Isi catatan maksimal 2000 karakter.");
    }
}

public class AddConversationNoteCommandHandler
    : IRequestHandler<AddConversationNoteCommand, Result<ConversationNoteDto>>
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public AddConversationNoteCommandHandler(IAppDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<Result<ConversationNoteDto>> Handle(
        AddConversationNoteCommand request, CancellationToken cancellationToken)
    {
        var exists = await _db.Conversations.AnyAsync(c => c.Id == request.ConversationId, cancellationToken);
        if (!exists)
        {
            return Result<ConversationNoteDto>.Failure(Error.NotFound("Percakapan tidak ditemukan."));
        }

        var note = new ConversationNote
        {
            ConversationId = request.ConversationId,
            Body = request.Body.Trim(),
            CreatedByUserId = _currentUser.UserId
        };
        _db.ConversationNotes.Add(note);
        await _db.SaveChangesAsync(cancellationToken);
        return Result<ConversationNoteDto>.Success(
            ConversationNoteDto.From(note, new Dictionary<Guid, string>()));
    }
}
