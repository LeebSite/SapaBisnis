using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Application.Features.Products;

public record GetProductByIdQuery(Guid Id) : IRequest<Result<ProductDto>>;

public class GetProductByIdQueryHandler : IRequestHandler<GetProductByIdQuery, Result<ProductDto>>
{
    private readonly IAppDbContext _db;

    public GetProductByIdQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<ProductDto>> Handle(GetProductByIdQuery request, CancellationToken cancellationToken)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);
        if (product is null)
        {
            return Result<ProductDto>.Failure(Error.NotFound("Produk tidak ditemukan."));
        }

        return Result<ProductDto>.Success(ProductDto.From(product));
    }
}
