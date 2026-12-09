using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Orders;

/// <summary>
/// Daftar order, terbaru dulu. Bisa disaring per kontak dan per status
/// (Created / Paid / Cancelled).
/// </summary>
public record ListOrdersQuery(
    PaginationParams Params,
    Guid? ContactId,
    string? Status) : IRequest<Result<PagedResult<OrderDto>>>;

public class ListOrdersQueryHandler
    : IRequestHandler<ListOrdersQuery, Result<PagedResult<OrderDto>>>
{
    private readonly IAppDbContext _db;

    public ListOrdersQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<PagedResult<OrderDto>>> Handle(
        ListOrdersQuery request, CancellationToken cancellationToken)
    {
        var p = request.Params;
        var query = _db.Orders
            .Include(o => o.Contact)
            .Include(o => o.Items)
            .AsQueryable();

        if (request.ContactId is not null)
        {
            query = query.Where(o => o.ContactId == request.ContactId.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse<OrderStatus>(request.Status, ignoreCase: true, out var status))
        {
            query = query.Where(o => o.Status == status);
        }

        query = query.OrderByDescending(o => o.CreatedAt);

        var total = await query.CountAsync(cancellationToken);
        var entities = await query
            .Skip((p.Page - 1) * p.PageSize)
            .Take(p.PageSize)
            .ToListAsync(cancellationToken);

        return Result<PagedResult<OrderDto>>.Success(
            new PagedResult<OrderDto>(
                entities.Select(OrderDto.From).ToList(),
                total, p.Page, p.PageSize));
    }
}

/// <summary>Detail satu order beserta item-itemnya.</summary>
public record GetOrderQuery(Guid Id) : IRequest<Result<OrderDto>>;

public class GetOrderQueryHandler
    : IRequestHandler<GetOrderQuery, Result<OrderDto>>
{
    private readonly IAppDbContext _db;

    public GetOrderQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<OrderDto>> Handle(
        GetOrderQuery request, CancellationToken cancellationToken)
    {
        var order = await _db.Orders
            .Include(o => o.Contact)
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == request.Id, cancellationToken);
        if (order is null)
        {
            return Result<OrderDto>.Failure(Error.NotFound("Order tidak ditemukan."));
        }

        return Result<OrderDto>.Success(OrderDto.From(order));
    }
}

/// <summary>
/// Batalkan order. Hanya order yang masih Created yang bisa dibatalkan;
/// order yang sudah Paid tidak bisa dibatalkan dari sini (refund
/// masuk backlog Pro).
/// </summary>
public record CancelOrderCommand(Guid Id) : IRequest<Result<OrderDto>>;

public class CancelOrderCommandHandler
    : IRequestHandler<CancelOrderCommand, Result<OrderDto>>
{
    private readonly IAppDbContext _db;

    public CancelOrderCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<OrderDto>> Handle(
        CancelOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await _db.Orders
            .Include(o => o.Contact)
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == request.Id, cancellationToken);
        if (order is null)
        {
            return Result<OrderDto>.Failure(Error.NotFound("Order tidak ditemukan."));
        }
        if (order.Status == OrderStatus.Paid)
        {
            return Result<OrderDto>.Failure(Error.Conflict("Order yang sudah dibayar tidak bisa dibatalkan."));
        }
        if (order.Status == OrderStatus.Cancelled)
        {
            return Result<OrderDto>.Failure(Error.Conflict("Order sudah dibatalkan."));
        }

        order.Status = OrderStatus.Cancelled;
        await _db.SaveChangesAsync(cancellationToken);

        return Result<OrderDto>.Success(OrderDto.From(order));
    }
}
