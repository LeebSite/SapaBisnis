using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Identity;

namespace SapaBisnis.Application.Features.Inbox;

/// <summary>
/// Assign percakapan ke satu agent (AppUser). AgentId null berarti melepas
/// assign — percakapan kembali tidak bertuan dan bisa diambil agent lain.
/// Inilah yang memungkinkan dua akun agent bergantian menangani satu
/// percakapan (bukti selesai Tahap 2, Blueprint Bab 8).
/// </summary>
public record AssignConversationCommand(Guid ConversationId, Guid? AgentId) : IRequest<Result<ConversationDetailDto>>;

public class AssignConversationCommandHandler : IRequestHandler<AssignConversationCommand, Result<ConversationDetailDto>>
{
    private readonly IAppDbContext _db;
    private readonly UserManager<AppUser> _users;
    private readonly IDateTimeService _clock;

    public AssignConversationCommandHandler(IAppDbContext db, UserManager<AppUser> users, IDateTimeService clock)
    {
        _db = db;
        _users = users;
        _clock = clock;
    }

    public async Task<Result<ConversationDetailDto>> Handle(
        AssignConversationCommand request, CancellationToken cancellationToken)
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

        if (request.AgentId is not null)
        {
            var agent = await _users.FindByIdAsync(request.AgentId.Value.ToString());
            if (agent is null)
            {
                return Result<ConversationDetailDto>.Failure(Error.NotFound("Agent tidak ditemukan."));
            }
        }

        conversation.AssignedAgentId = request.AgentId;
        conversation.AssignedAt = request.AgentId is null ? null : _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        var agentNames = await InboxMapper.LoadAgentNamesAsync(
            _users,
            conversation.Notes.Select(n => n.CreatedByUserId).Append(conversation.AssignedAgentId),
            cancellationToken);
        return Result<ConversationDetailDto>.Success(InboxMapper.ToDetailDto(conversation, agentNames));
    }
}
