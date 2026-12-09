using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Application.Features.Catalog;

/// <summary>
/// Hapus item katalog (soft delete). Order lama yang sudah memakai
/// item ini tidak ikut berubah — nama dan harga sudah disalin
/// (snapshot) ke `OrderItem` saat order dibuat.
/// </summary>
public record DeleteCatalogItemCommand(Guid Id) : IRequest<Result>;

public class DeleteCatalogItemCommandHandler
    : IRequestHandler<DeleteCatalogItemCommand, Result>
{
    private readonly IAppDbContext _db;

    public DeleteCatalogItemCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result> Handle(
        DeleteCatalogItemCommand request, CancellationToken cancellationToken)
    {
        var item = await _db.CatalogItems
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);
        if (item is null)
        {
            return Result.Failure(Error.NotFound("Item katalog tidak ditemukan."));
        }

        _db.CatalogItems.Remove(item);
        await _db.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
