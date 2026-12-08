using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;
using SapaBisnis.Domain.Identity;

namespace SapaBisnis.Application.Features.Inbox;

/// <summary>
/// Detail percakapan + riwayat pesan untuk dibuka di inbox.
/// Membaca detail menandai pesan masuk yang belum dibaca sebagai sudah dibaca,
/// supaya jumlah belum dibaca di daftar percakapan selalu akurat.
/// </summary>
public record GetConversationQuery(Guid ConversationId) : IRequest<Result<ConversationDetailDto>>;

public class GetConversationQueryHandler : IRequestHandler<GetConversationQuery, Result<ConversationDetailDto>>
{
    private readonly IAppDbContext _db;
    private readonly UserManager<AppUser> _users;

    public GetConversationQueryHandler(IAppDbContext db, UserManager<AppUser> users)
    {
        _db = db;
        _users = users;
    }

    public async Task<Result<ConversationDetailDto>> Handle(
        GetConversationQuery request, CancellationToken cancellationToken)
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

        var unread = conversation.Messages
            .Where(m => m.Direction == MessageDirection.In && !m.IsRead)
            .ToList();
        if (unread.Count > 0)
        {
            foreach (var message in unread)
            {
                message.IsRead = true;
            }
            await _db.SaveChangesAsync(cancellationToken);
        }

        var agentIds = conversation.Notes
            .Select(n => n.CreatedByUserId)
            .Append(conversation.AssignedAgentId);
        var agentNames = await InboxMapper.LoadAgentNamesAsync(_users, agentIds, cancellationToken);

        return Result<ConversationDetailDto>.Success(InboxMapper.ToDetailDto(conversation, agentNames));
    }
}
