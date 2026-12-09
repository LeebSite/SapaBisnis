using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Application.Features.Catalog;

/// <summary>
/// Ubah item katalog: nama, harga, deskripsi, kategori, dan status
/// tersedia / habis. Menandai item habis di sini yang membuat item
/// tidak bisa lagi dimasukkan ke order baru (lihat CreateOrderCommand).
/// </summary>
public record UpdateCatalogItemCommand(
    Guid Id,
    string Name,
    string? Description,
    string? Category,
    decimal Price,
    bool IsAvailable) : IRequest<Result<CatalogItemDto>>;

public class UpdateCatalogItemCommandValidator : AbstractValidator<UpdateCatalogItemCommand>
{
    public UpdateCatalogItemCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().WithMessage("Nama item wajib diisi.");
        RuleFor(x => x.Name).MaximumLength(200).WithMessage("Nama item maksimal 200 karakter.");
        RuleFor(x => x.Description).MaximumLength(2000).WithMessage("Deskripsi maksimal 2000 karakter.");
        RuleFor(x => x.Category).MaximumLength(100).WithMessage("Kategori maksimal 100 karakter.");
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0).WithMessage("Harga tidak boleh negatif.");
    }
}

public class UpdateCatalogItemCommandHandler
    : IRequestHandler<UpdateCatalogItemCommand, Result<CatalogItemDto>>
{
    private readonly IAppDbContext _db;

    public UpdateCatalogItemCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<CatalogItemDto>> Handle(
        UpdateCatalogItemCommand request, CancellationToken cancellationToken)
    {
        var item = await _db.CatalogItems
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);
        if (item is null)
        {
            return Result<CatalogItemDto>.Failure(Error.NotFound("Item katalog tidak ditemukan."));
        }

        item.Name = request.Name.Trim();
        item.Description = request.Description?.Trim();
        item.Category = request.Category?.Trim();
        item.Price = request.Price;
        item.IsAvailable = request.IsAvailable;
        await _db.SaveChangesAsync(cancellationToken);

        return Result<CatalogItemDto>.Success(CatalogItemDto.From(item));
    }
}
