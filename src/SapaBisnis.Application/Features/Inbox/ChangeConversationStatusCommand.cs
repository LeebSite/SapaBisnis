using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;
using SapaBisnis.Domain.Identity;

namespace SapaBisnis.Application.Features.Inbox;

/// <summary>Ubah status percakapan: Open / Pending / Resolved.</summary>
public record ChangeConversationStatusCommand(Guid ConversationId, ConversationStatus Status)
    : IRequest<Result<ConversationDetailDto>>;

public class ChangeConversationStatusCommandValidator : AbstractValidator<ChangeConversationStatusCommand>
{
    public ChangeConversationStatusCommandValidator()
    {
        RuleFor(x => x.Status).IsInEnum().WithMessage("Status tidak dikenal. Isi Open, Pending, atau Resolved.");
    }
}

public class ChangeConversationStatusCommandHandler
    : IRequestHandler<ChangeConversationStatusCommand, Result<ConversationDetailDto>>
{
    private readonly IAppDbContext _db;
    private readonly UserManager<AppUser> _users;

    public ChangeConversationStatusCommandHandler(IAppDbContext db, UserManager<AppUser> users)
    {
        _db = db;
        _users = users;
    }

    public async Task<Result<ConversationDetailDto>> Handle(
        ChangeConversationStatusCommand request, CancellationToken cancellationToken)
    {
        var conversation = await _db.Conversations
            .Include(c => c.Contact)
            .Include(c => c.Labels)
            .Include(c => c.Notes)
            .Include(c => c.Messages)
            .FirstOrDefaultAsync(c => c.Id == request.ConversationId, cancellationToken);
        if (conversation is null)
        {
            return Result<ConversationDetailDto>.Failure(Error.NotFound("Percakapan tidak ditemukan."));
        }

        conversation.Status = request.Status;
        await _db.SaveChangesAsync(cancellationToken);

        var agentNames = await InboxMapper.LoadAgentNamesAsync(
            _users,
            conversation.Notes.Select(n => n.CreatedByUserId).Append(conversation.AssignedAgentId),
            cancellationToken);
        return Result<ConversationDetailDto>.Success(InboxMapper.ToDetailDto(conversation, agentNames));
    }
}
