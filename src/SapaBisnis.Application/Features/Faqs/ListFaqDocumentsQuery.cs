using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Application.Features.Faqs;

/// <summary>
/// Daftar dokumen FAQ toko, terbaru dulu. Bisa disaring hanya yang aktif
/// (`activeOnly = true`, dipakai AI agent saat menjawab).
/// </summary>
public record ListFaqDocumentsQuery(
    PaginationParams Params,
    bool? ActiveOnly) : IRequest<Result<PagedResult<FaqDocumentDto>>>;

public class ListFaqDocumentsQueryHandler
    : IRequestHandler<ListFaqDocumentsQuery, Result<PagedResult<FaqDocumentDto>>>
{
    private readonly IAppDbContext _db;

    public ListFaqDocumentsQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<PagedResult<FaqDocumentDto>>> Handle(
        ListFaqDocumentsQuery request, CancellationToken cancellationToken)
    {
        var p = request.Params;
        var query = _db.FaqDocuments.AsQueryable();

        if (!string.IsNullOrWhiteSpace(p.Search))
        {
            var search = p.Search.Trim();
            query = query.Where(f =>
                f.Question.Contains(search)
                || f.Answer.Contains(search)
                || (f.Keywords != null && f.Keywords.Contains(search)));
        }

        if (request.ActiveOnly is true)
        {
            query = query.Where(f => f.IsActive);
        }

        query = query.OrderByDescending(f => f.CreatedAt);

        var total = await query.CountAsync(cancellationToken);
        var entities = await query
            .Skip((p.Page - 1) * p.PageSize)
            .Take(p.PageSize)
            .ToListAsync(cancellationToken);

        return Result<PagedResult<FaqDocumentDto>>.Success(
            new PagedResult<FaqDocumentDto>(
                entities.Select(FaqDocumentDto.From).ToList(),
                total, p.Page, p.PageSize));
    }
}

/// <summary>Detail satu dokumen FAQ.</summary>
public record GetFaqDocumentQuery(Guid Id) : IRequest<Result<FaqDocumentDto>>;

public class GetFaqDocumentQueryHandler
    : IRequestHandler<GetFaqDocumentQuery, Result<FaqDocumentDto>>
{
    private readonly IAppDbContext _db;

    public GetFaqDocumentQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<FaqDocumentDto>> Handle(
        GetFaqDocumentQuery request, CancellationToken cancellationToken)
    {
        var faq = await _db.FaqDocuments
            .FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken);
        if (faq is null)
        {
            return Result<FaqDocumentDto>.Failure(Error.NotFound("FAQ tidak ditemukan."));
        }

        return Result<FaqDocumentDto>.Success(FaqDocumentDto.From(faq));
    }
}
