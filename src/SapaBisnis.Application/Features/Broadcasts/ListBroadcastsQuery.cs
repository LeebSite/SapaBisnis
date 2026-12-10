using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Broadcasts;

/// <summary>Daftar broadcast, terbaru dulu. Bisa disaring per status.</summary>
public record ListBroadcastsQuery(
    PaginationParams Params,
    string? Status) : IRequest<Result<PagedResult<BroadcastDto>>>;

public class ListBroadcastsQueryHandler
    : IRequestHandler<ListBroadcastsQuery, Result<PagedResult<BroadcastDto>>>
{
    private readonly IAppDbContext _db;

    public ListBroadcastsQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<PagedResult<BroadcastDto>>> Handle(
        ListBroadcastsQuery request, CancellationToken cancellationToken)
    {
        var p = request.Params;
        var query = _db.Broadcasts
            .Include(b => b.MessageTemplate)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse<BroadcastStatus>(request.Status, ignoreCase: true, out var status))
        {
            query = query.Where(b => b.Status == status);
        }

        query = query.OrderByDescending(b => b.CreatedAt);

        var total = await query.CountAsync(cancellationToken);
        var entities = await query
            .Skip((p.Page - 1) * p.PageSize)
            .Take(p.PageSize)
            .ToListAsync(cancellationToken);

        return Result<PagedResult<BroadcastDto>>.Success(
            new PagedResult<BroadcastDto>(
                entities.Select(b => BroadcastDto.From(b)).ToList(),
                total, p.Page, p.PageSize));
    }
}

/// <summary>Detail broadcast + seluruh penerima dan status kirim per kontak.</summary>
public record GetBroadcastQuery(Guid Id) : IRequest<Result<BroadcastDto>>;

public class GetBroadcastQueryHandler
    : IRequestHandler<GetBroadcastQuery, Result<BroadcastDto>>
{
    private readonly IAppDbContext _db;

    public GetBroadcastQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<BroadcastDto>> Handle(
        GetBroadcastQuery request, CancellationToken cancellationToken)
    {
        var broadcast = await _db.Broadcasts
            .Include(b => b.MessageTemplate)
            .Include(b => b.Recipients)
            .ThenInclude(r => r.Contact)
            .FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken);
        if (broadcast is null)
        {
            return Result<BroadcastDto>.Failure(Error.NotFound("Broadcast tidak ditemukan."));
        }

        var recipients = broadcast.Recipients
            .OrderBy(r => r.CreatedAt)
            .Select(BroadcastRecipientDto.From)
            .ToList();

        return Result<BroadcastDto>.Success(BroadcastDto.From(broadcast, recipients));
    }
}
