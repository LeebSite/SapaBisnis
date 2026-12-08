using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Application.Features.Contacts;

/// <summary>
/// Daftar kontak, terbaru dulu. Bisa dicari lewat
/// <see cref="PaginationParams.Search"/> (nama / nomor), disaring per
/// label (cocok persis, tanpa huruf besar-kecil) dan per status opt-in
/// broadcast (dipakai Tahap 6 untuk memilih target broadcast).
/// </summary>
public record ListContactsQuery(
    PaginationParams Params,
    string? Label,
    bool? OptInBroadcast) : IRequest<Result<PagedResult<ContactDto>>>;

public class ListContactsQueryHandler : IRequestHandler<ListContactsQuery, Result<PagedResult<ContactDto>>>
{
    private readonly IAppDbContext _db;

    public ListContactsQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<PagedResult<ContactDto>>> Handle(
        ListContactsQuery request, CancellationToken cancellationToken)
    {
        var p = request.Params;
        var query = _db.Contacts
            .Include(c => c.Labels)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(p.Search))
        {
            var search = p.Search.Trim();
            query = query.Where(c =>
                (c.Name != null && c.Name.Contains(search))
                || c.PhoneNumber.Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(request.Label))
        {
            var label = request.Label.Trim().ToLower();
            query = query.Where(c => c.Labels.Any(l => l.Label.ToLower() == label));
        }

        if (request.OptInBroadcast is not null)
        {
            query = query.Where(c => c.OptInBroadcast == request.OptInBroadcast.Value);
        }

        query = query.OrderByDescending(c => c.CreatedAt);

        var total = await query.CountAsync(cancellationToken);
        var entities = await query
            .Skip((p.Page - 1) * p.PageSize)
            .Take(p.PageSize)
            .ToListAsync(cancellationToken);

        var ids = entities.Select(c => c.Id).ToList();
        var conversationCounts = ids.Count == 0
            ? new Dictionary<Guid, int>()
            : await _db.Conversations
                .Where(c => ids.Contains(c.ContactId))
                .GroupBy(c => c.ContactId)
                .Select(g => new { ContactId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.ContactId, x => x.Count, cancellationToken);
        var dealCounts = ids.Count == 0
            ? new Dictionary<Guid, int>()
            : await _db.Deals
                .Where(d => ids.Contains(d.ContactId))
                .GroupBy(d => d.ContactId)
                .Select(g => new { ContactId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.ContactId, x => x.Count, cancellationToken);

        var items = entities.Select(c => ContactDto.From(
            c,
            conversationCounts.TryGetValue(c.Id, out var conv) ? conv : 0,
            dealCounts.TryGetValue(c.Id, out var deal) ? deal : 0)).ToList();

        return Result<PagedResult<ContactDto>>.Success(new PagedResult<ContactDto>
        {
            Items = items,
            TotalCount = total,
            Page = p.Page,
            PageSize = p.PageSize
        });
    }
}
