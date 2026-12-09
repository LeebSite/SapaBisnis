using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Application.Features.Payments;

/// <summary>Baca pembayaran: daftar per order, dan detail satu pembayaran.</summary>
public record GetPaymentsForOrderQuery(Guid OrderId) : IRequest<Result<IReadOnlyList<PaymentDto>>>;

public record GetPaymentQuery(Guid PaymentId) : IRequest<Result<PaymentDto>>;

public class GetPaymentsForOrderQueryValidator : AbstractValidator<GetPaymentsForOrderQuery>
{
    public GetPaymentsForOrderQueryValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
    }
}

public class GetPaymentQueryValidator : AbstractValidator<GetPaymentQuery>
{
    public GetPaymentQueryValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty();
    }
}

public class GetPaymentsForOrderQueryHandler
    : IRequestHandler<GetPaymentsForOrderQuery, Result<IReadOnlyList<PaymentDto>>>
{
    private readonly IAppDbContext _db;

    public GetPaymentsForOrderQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<IReadOnlyList<PaymentDto>>> Handle(
        GetPaymentsForOrderQuery request, CancellationToken cancellationToken)
    {
        var orderExists = await _db.Orders.AnyAsync(o => o.Id == request.OrderId, cancellationToken);
        if (!orderExists)
        {
            return Result<IReadOnlyList<PaymentDto>>.Failure(Error.NotFound("Order tidak ditemukan."));
        }

        var payments = await _db.Payments
            .Where(p => p.OrderId == request.OrderId)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<PaymentDto>>.Success(payments.Select(PaymentDto.From).ToList());
    }
}

public class GetPaymentQueryHandler : IRequestHandler<GetPaymentQuery, Result<PaymentDto>>
{
    private readonly IAppDbContext _db;

    public GetPaymentQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<PaymentDto>> Handle(
        GetPaymentQuery request, CancellationToken cancellationToken)
    {
        var payment = await _db.Payments
            .FirstOrDefaultAsync(p => p.Id == request.PaymentId, cancellationToken);
        if (payment is null)
        {
            return Result<PaymentDto>.Failure(Error.NotFound("Pembayaran tidak ditemukan."));
        }

        return Result<PaymentDto>.Success(PaymentDto.From(payment));
    }
}
