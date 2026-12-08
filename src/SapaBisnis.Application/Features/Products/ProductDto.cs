using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Products;

public record ProductDto(
    Guid Id,
    string Name,
    string? Description,
    decimal Price,
    int Stock,
    bool IsAvailable,
    DateTimeOffset CreatedAt)
{
    public static ProductDto From(Product p) => new(
        p.Id, p.Name, p.Description, p.Price, p.Stock, p.IsAvailable, p.CreatedAt);
}
