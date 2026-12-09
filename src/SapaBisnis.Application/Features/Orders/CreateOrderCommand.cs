using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Orders;

/// <summary>
/// Buat order dari chat (Blueprint Bab 7, Tahap 4): agent memilih
/// kontak + item katalog, total dihitung server dari harga katalog —
/// bukan dari angka yang dikirim client. Item habis tidak bisa
/// dimasukkan ke order (ditolak 409). Satu order disimpan dalam satu
/// `SaveChanges` bersama semua itemnya.
/// </summary>
public record CreateOrderCommand(
    Guid ContactId,
    Guid? ConversationId,
    Guid? DealId,
    string? Notes,
    IReadOnlyList<OrderItemRequest> Items) : IRequest<Result<OrderDto>>;

public class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator()
    {
        RuleFor(x => x.ContactId).NotEmpty();
        RuleFor(x => x.Items).NotEmpty().WithMessage("Order harus berisi minimal satu item.");
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.CatalogItemId).NotEmpty();
            item.RuleFor(i => i.Quantity).GreaterThan(0).WithMessage("Jumlah item minimal 1.");
        });
        RuleFor(x => x.Notes).MaximumLength(2000).WithMessage("Catatan maksimal 2000 karakter.");
    }
}

public class CreateOrderCommandHandler
    : IRequestHandler<CreateOrderCommand, Result<OrderDto>>
{
    private readonly IAppDbContext _db;

    public CreateOrderCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<OrderDto>> Handle(
        CreateOrderCommand request, CancellationToken cancellationToken)
    {
        var contact = await _db.Contacts
            .FirstOrDefaultAsync(c => c.Id == request.ContactId, cancellationToken);
        if (contact is null)
        {
            return Result<OrderDto>.Failure(Error.NotFound("Kontak tidak ditemukan."));
        }

        if (request.ConversationId is not null)
        {
            var conversationExists = await _db.Conversations
                .AnyAsync(c => c.Id == request.ConversationId.Value, cancellationToken);
            if (!conversationExists)
            {
                return Result<OrderDto>.Failure(Error.NotFound("Percakapan tidak ditemukan."));
            }
        }

        if (request.DealId is not null)
        {
            var dealExists = await _db.Deals
                .AnyAsync(d => d.Id == request.DealId.Value, cancellationToken);
            if (!dealExists)
            {
                return Result<OrderDto>.Failure(Error.NotFound("Kartu deal tidak ditemukan."));
            }
        }

        var itemIds = request.Items.Select(i => i.CatalogItemId).Distinct().ToList();
        var katalog = await _db.CatalogItems
            .Where(i => itemIds.Contains(i.Id))
            .ToListAsync(cancellationToken);

        var order = new Order
        {
            ContactId = request.ContactId,
            ConversationId = request.ConversationId,
            DealId = request.DealId,
            Notes = request.Notes?.Trim(),
            Status = OrderStatus.Created
        };

        foreach (var diminta in request.Items)
        {
            var item = katalog.FirstOrDefault(i => i.Id == diminta.CatalogItemId);
            if (item is null)
            {
                return Result<OrderDto>.Failure(Error.NotFound("Item katalog tidak ditemukan."));
            }
            if (!item.IsAvailable)
            {
                return Result<OrderDto>.Failure(Error.Conflict(
                    $"Item \"{item.Name}\" sedang habis dan tidak bisa dimasukkan ke order."));
            }

            order.Items.Add(new OrderItem
            {
                CatalogItemId = item.Id,
                Name = item.Name,
                Price = item.Price,
                Quantity = diminta.Quantity
            });
        }

        order.Total = order.Items.Sum(i => i.Subtotal);
        _db.Orders.Add(order);
        await _db.SaveChangesAsync(cancellationToken);

        var dibuat = await _db.Orders
            .Include(o => o.Contact)
            .Include(o => o.Items)
            .FirstAsync(o => o.Id == order.Id, cancellationToken);
        return Result<OrderDto>.Success(OrderDto.From(dibuat));
    }
}
