using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Application.Features.Templates;

/// <summary>
/// Daftar template pesan, terbaru dulu. Bisa disaring hanya yang aktif
/// (`activeOnly = true`, dipakai saat membuat broadcast) dan per kategori.
/// </summary>
public record ListMessageTemplatesQuery(
    PaginationParams Params,
    bool? ActiveOnly,
    string? Category) : IRequest<Result<PagedResult<MessageTemplateDto>>>;

public class ListMessageTemplatesQueryHandler
    : IRequestHandler<ListMessageTemplatesQuery, Result<PagedResult<MessageTemplateDto>>>
{
    private readonly IAppDbContext _db;

    public ListMessageTemplatesQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<PagedResult<MessageTemplateDto>>> Handle(
        ListMessageTemplatesQuery request, CancellationToken cancellationToken)
    {
        var p = request.Params;
        var query = _db.MessageTemplates.AsQueryable();

        if (!string.IsNullOrWhiteSpace(p.Search))
        {
            var search = p.Search.Trim();
            query = query.Where(t =>
                t.Name.Contains(search)
                || t.Body.Contains(search));
        }

        if (request.ActiveOnly is true)
        {
            query = query.Where(t => t.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(request.Category))
        {
            var category = request.Category.Trim().ToLower();
            query = query.Where(t => t.Category.ToLower() == category);
        }

        query = query.OrderByDescending(t => t.CreatedAt);

        var total = await query.CountAsync(cancellationToken);
        var entities = await query
            .Skip((p.Page - 1) * p.PageSize)
            .Take(p.PageSize)
            .ToListAsync(cancellationToken);

        return Result<PagedResult<MessageTemplateDto>>.Success(
            new PagedResult<MessageTemplateDto>(
                entities.Select(MessageTemplateDto.From).ToList(),
                total, p.Page, p.PageSize));
    }
}

/// <summary>Detail satu template pesan.</summary>
public record GetMessageTemplateQuery(Guid Id) : IRequest<Result<MessageTemplateDto>>;

public class GetMessageTemplateQueryHandler
    : IRequestHandler<GetMessageTemplateQuery, Result<MessageTemplateDto>>
{
    private readonly IAppDbContext _db;

    public GetMessageTemplateQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<MessageTemplateDto>> Handle(
        GetMessageTemplateQuery request, CancellationToken cancellationToken)
    {
        var template = await _db.MessageTemplates
            .FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);
        if (template is null)
        {
            return Result<MessageTemplateDto>.Failure(Error.NotFound("Template tidak ditemukan."));
        }

        return Result<MessageTemplateDto>.Success(MessageTemplateDto.From(template));
    }
}
