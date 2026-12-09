using FluentValidation;
using MediatR;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Catalog;

/// <summary>
/// Tambah item katalog baru, mis. "Kaos polos" atau "Sewa Lapangan 1".
/// Harga dalam rupiah, tidak boleh negatif. Item baru langsung
/// tersedia, kecuali IsAvailable diisi false.
/// </summary>
public record CreateCatalogItemCommand(
    string Name,
    string? Description,
    string? Category,
    decimal Price,
    bool IsAvailable = true) : IRequest<Result<CatalogItemDto>>;

public class CreateCatalogItemCommandValidator : AbstractValidator<CreateCatalogItemCommand>
{
    public CreateCatalogItemCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Nama item wajib diisi.");
        RuleFor(x => x.Name).MaximumLength(200).WithMessage("Nama item maksimal 200 karakter.");
        RuleFor(x => x.Description).MaximumLength(2000).WithMessage("Deskripsi maksimal 2000 karakter.");
        RuleFor(x => x.Category).MaximumLength(100).WithMessage("Kategori maksimal 100 karakter.");
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0).WithMessage("Harga tidak boleh negatif.");
    }
}

public class CreateCatalogItemCommandHandler
    : IRequestHandler<CreateCatalogItemCommand, Result<CatalogItemDto>>
{
    private readonly IAppDbContext _db;

    public CreateCatalogItemCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<CatalogItemDto>> Handle(
        CreateCatalogItemCommand request, CancellationToken cancellationToken)
    {
        var item = new CatalogItem
        {
            Name = request.Name.Trim(),
            Description = request.Description?.Trim(),
            Category = request.Category?.Trim(),
            Price = request.Price,
            IsAvailable = request.IsAvailable
        };
        _db.CatalogItems.Add(item);
        await _db.SaveChangesAsync(cancellationToken);

        return Result<CatalogItemDto>.Success(CatalogItemDto.From(item));
    }
}
