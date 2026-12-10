using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;
using SapaBisnis.Domain.Identity;

namespace SapaBisnis.Application.Features.Inbox;

/// <summary>
/// Nyalakan / matikan AI agent untuk satu percakapan (Tahap 6).
/// Mematikan AI berarti agent manusia yang menangani — cocok saat
/// percakapan butuh sentuhan personal. Menyalakan lagi mengembalikan
/// balasan otomatis untuk pesan masuk berikutnya.
/// </summary>
public record ToggleAiConversationCommand(Guid ConversationId, bool AiEnabled)
    : IRequest<Result<ConversationDetailDto>>;

public class ToggleAiConversationCommandHandler
    : IRequestHandler<ToggleAiConversationCommand, Result<ConversationDetailDto>>
{
    private readonly IAppDbContext _db;
    private readonly UserManager<AppUser> _users;

    public ToggleAiConversationCommandHandler(IAppDbContext db, UserManager<AppUser> users)
    {
        _db = db;
        _users = users;
    }

    public async Task<Result<ConversationDetailDto>> Handle(
        ToggleAiConversationCommand request, CancellationToken cancellationToken)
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

        conversation.AiEnabled = request.AiEnabled;
        await _db.SaveChangesAsync(cancellationToken);

        var agentIds = conversation.Notes
            .Select(n => n.CreatedByUserId)
            .Append(conversation.AssignedAgentId);
        var agentNames = await InboxMapper.LoadAgentNamesAsync(_users, agentIds, cancellationToken);
        return Result<ConversationDetailDto>.Success(InboxMapper.ToDetailDto(conversation, agentNames));
    }
}

/// <summary>
/// Serahkan percakapan ke manusia secara manual (Tahap 6): AI dimatikan,
/// status jadi Pending bila masih Open, dan catatan internal ditambahkan
/// supaya tim tahu kenapa percakapan ini diambil alih.
/// </summary>
public record HandoffConversationCommand(Guid ConversationId, string? Reason)
    : IRequest<Result<ConversationDetailDto>>;

public class HandoffConversationCommandHandler
    : IRequestHandler<HandoffConversationCommand, Result<ConversationDetailDto>>
{
    private readonly IAppDbContext _db;
    private readonly UserManager<AppUser> _users;
    private readonly ICurrentUserService _currentUser;

    public HandoffConversationCommandHandler(
        IAppDbContext db, UserManager<AppUser> users, ICurrentUserService currentUser)
    {
        _db = db;
        _users = users;
        _currentUser = currentUser;
    }

    public async Task<Result<ConversationDetailDto>> Handle(
        HandoffConversationCommand request, CancellationToken cancellationToken)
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

        conversation.AiEnabled = false;
        if (conversation.Status == ConversationStatus.Open)
        {
            conversation.Status = ConversationStatus.Pending;
        }

        _db.ConversationNotes.Add(new ConversationNote
        {
            ConversationId = conversation.Id,
            Body = "Agent mengambil alih dari AI"
                + (string.IsNullOrWhiteSpace(request.Reason) ? "." : ": " + request.Reason.Trim()),
            CreatedByUserId = _currentUser.UserId
        });

        await _db.SaveChangesAsync(cancellationToken);

        var agentIds = conversation.Notes
            .Select(n => n.CreatedByUserId)
            .Append(conversation.AssignedAgentId);
        var agentNames = await InboxMapper.LoadAgentNamesAsync(_users, agentIds, cancellationToken);
        return Result<ConversationDetailDto>.Success(InboxMapper.ToDetailDto(conversation, agentNames));
    }
}
