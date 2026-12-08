using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;
using SapaBisnis.Domain.Identity;

namespace SapaBisnis.Application.Features.Inbox;

/// <summary>
/// Daftar percakapan untuk inbox tim. Bisa disaring per status
/// ("Open"/"Pending"/"Resolved", tanpa huruf besar-kecil) dan dicari
/// lewat <see cref="PaginationParams.Search"/> (nama / nomor kontak).
/// Diurutkan dari pesan terakhir yang terbaru.
/// </summary>
public record ListConversationsQuery(PaginationParams Params, string? Status) : IRequest<Result<PagedResult<ConversationListDto>>>;

public class ListConversationsQueryHandler
    : IRequestHandler<ListConversationsQuery, Result<PagedResult<ConversationListDto>>>
{
    private readonly IAppDbContext _db;
    private readonly UserManager<AppUser> _users;

    public ListConversationsQueryHandler(IAppDbContext db, UserManager<AppUser> users)
    {
        _db = db;
        _users = users;
    }

    public async Task<Result<PagedResult<ConversationListDto>>> Handle(
        ListConversationsQuery request, CancellationToken cancellationToken)
    {
        ConversationStatus? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (!Enum.TryParse<ConversationStatus>(request.Status.Trim(), ignoreCase: true, out var parsed))
            {
                return Result<PagedResult<ConversationListDto>>.Failure(
                    Error.Validation("Status tidak dikenal. Isi Open, Pending, atau Resolved."));
            }
            status = parsed;
        }

        var p = request.Params;
        var query = _db.Conversations
            .Include(c => c.Contact)
            .Include(c => c.Labels)
            .AsQueryable();

        if (status is not null)
        {
            query = query.Where(c => c.Status == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(p.Search))
        {
            var search = p.Search.Trim();
            query = query.Where(c =>
                (c.Contact.Name != null && c.Contact.Name.Contains(search))
                || c.Contact.PhoneNumber.Contains(search));
        }

        query = query.OrderByDescending(c => c.LastMessageAt ?? c.CreatedAt);

        var total = await query.CountAsync(cancellationToken);
        var entities = await query
            .Skip((p.Page - 1) * p.PageSize)
            .Take(p.PageSize)
            .ToListAsync(cancellationToken);

        var ids = entities.Select(c => c.Id).ToList();
        var messages = ids.Count == 0
            ? []
            : await _db.Messages
                .Where(m => ids.Contains(m.ConversationId))
                .OrderByDescending(m => m.SentAt)
                .ToListAsync(cancellationToken);

        var agentNames = await InboxMapper.LoadAgentNamesAsync(
            _users, entities.Select(c => c.AssignedAgentId), cancellationToken);

        var items = entities.Select(c =>
        {
            var conversationMessages = messages.Where(m => m.ConversationId == c.Id).ToList();
            var unread = conversationMessages.Count(m => m.Direction == MessageDirection.In && !m.IsRead);
            return InboxMapper.ToListDto(c, conversationMessages.FirstOrDefault(), unread, agentNames);
        }).ToList();

        return Result<PagedResult<ConversationListDto>>.Success(new PagedResult<ConversationListDto>
        {
            Items = items,
            TotalCount = total,
            Page = p.Page,
            PageSize = p.PageSize
        });
    }
}
