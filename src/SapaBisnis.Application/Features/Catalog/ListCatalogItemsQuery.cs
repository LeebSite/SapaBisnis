using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Application.Features.Catalog;

/// <summary>
/// Daftar item katalog, terbaru dulu. Bisa disaring hanya yang tersedia
/// (`availableOnly = true`, dipakai saat membuat order) dan per kategori.
/// </summary>
public record ListCatalogItemsQuery(
    PaginationParams Params,
    bool? AvailableOnly,
    string? Category) : IRequest<Result<PagedResult<CatalogItemDto>>>;

public class ListCatalogItemsQueryHandler
    : IRequestHandler<ListCatalogItemsQuery, Result<PagedResult<CatalogItemDto>>>
{
    private readonly IAppDbContext _db;

    public ListCatalogItemsQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<PagedResult<CatalogItemDto>>> Handle(
        ListCatalogItemsQuery request, CancellationToken cancellationToken)
    {
        var p = request.Params;
        var query = _db.CatalogItems.AsQueryable();

        if (!string.IsNullOrWhiteSpace(p.Search))
        {
            var search = p.Search.Trim();
            query = query.Where(i =>
                i.Name.Contains(search)
                || (i.Description != null && i.Description.Contains(search)));
        }

        if (request.AvailableOnly is true)
        {
            query = query.Where(i => i.IsAvailable);
        }

        if (!string.IsNullOrWhiteSpace(request.Category))
        {
            var category = request.Category.Trim().ToLower();
            query = query.Where(i => i.Category != null && i.Category.ToLower() == category);
        }

        query = query.OrderByDescending(i => i.CreatedAt);

        var total = await query.CountAsync(cancellationToken);
        var entities = await query
            .Skip((p.Page - 1) * p.PageSize)
            .Take(p.PageSize)
            .ToListAsync(cancellationToken);

        return Result<PagedResult<CatalogItemDto>>.Success(
            new PagedResult<CatalogItemDto>(
                entities.Select(CatalogItemDto.From).ToList(),
                total, p.Page, p.PageSize));
    }
}

/// <summary>Detail satu item katalog.</summary>
public record GetCatalogItemQuery(Guid Id) : IRequest<Result<CatalogItemDto>>;

public class GetCatalogItemQueryHandler
    : IRequestHandler<GetCatalogItemQuery, Result<CatalogItemDto>>
{
    private readonly IAppDbContext _db;

    public GetCatalogItemQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<CatalogItemDto>> Handle(
        GetCatalogItemQuery request, CancellationToken cancellationToken)
    {
        var item = await _db.CatalogItems
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);
        if (item is null)
        {
            return Result<CatalogItemDto>.Failure(Error.NotFound("Item katalog tidak ditemukan."));
        }

        return Result<CatalogItemDto>.Success(CatalogItemDto.From(item));
    }
}
