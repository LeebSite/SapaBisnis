using FluentValidation;
using MediatR;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Products;

public record CreateProductCommand(
    string Name,
    string? Description,
    decimal Price,
    int Stock,
    bool IsAvailable = true) : IRequest<Result<ProductDto>>;

public class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Stock).GreaterThanOrEqualTo(0);
    }
}

public class CreateProductCommandHandler : IRequestHandler<CreateProductCommand, Result<ProductDto>>
{
    private readonly IAppDbContext _db;

    public CreateProductCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<ProductDto>> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        var product = new Product
        {
            Name = request.Name,
            Description = request.Description,
            Price = request.Price,
            Stock = request.Stock,
            IsAvailable = request.IsAvailable
        };

        _db.Products.Add(product);
        await _db.SaveChangesAsync(cancellationToken);
        return Result<ProductDto>.Success(ProductDto.From(product));
    }
}
