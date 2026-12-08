using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Application.Features.Products;

public record ListProductsQuery(PaginationParams Params) : IRequest<Result<PagedResult<ProductDto>>>;

public class ListProductsQueryHandler : IRequestHandler<ListProductsQuery, Result<PagedResult<ProductDto>>>
{
    private readonly IAppDbContext _db;

    public ListProductsQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<PagedResult<ProductDto>>> Handle(ListProductsQuery request, CancellationToken cancellationToken)
    {
        var p = request.Params;
        var query = _db.Products.AsQueryable();

        if (!string.IsNullOrWhiteSpace(p.Search))
        {
            var search = p.Search.Trim();
            query = query.Where(x => x.Name.Contains(search) || (x.Description != null && x.Description.Contains(search)));
        }

        query = (p.SortBy?.ToLowerInvariant(), p.SortDescending) switch
        {
            ("price", true) => query.OrderByDescending(x => x.Price),
            ("price", false) => query.OrderBy(x => x.Price),
            ("name", true) => query.OrderByDescending(x => x.Name),
            ("name", false) => query.OrderBy(x => x.Name),
            (_, true) => query.OrderByDescending(x => x.CreatedAt),
            _ => query.OrderByDescending(x => x.CreatedAt)
        };

        var total = await query.CountAsync(cancellationToken);
        // Ambil entity dulu, baru map ke DTO di memori.
        // ProductDto.From tidak bisa diterjemahkan EF Core ke SQL.
        var entities = await query
            .Skip((p.Page - 1) * p.PageSize)
            .Take(p.PageSize)
            .ToListAsync(cancellationToken);
        var items = entities.Select(ProductDto.From).ToList();

        return Result<PagedResult<ProductDto>>.Success(new PagedResult<ProductDto>
        {
            Items = items,
            TotalCount = total,
            Page = p.Page,
            PageSize = p.PageSize
        });
    }
}
