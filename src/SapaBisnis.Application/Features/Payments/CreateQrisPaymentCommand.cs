using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Payments;

/// <summary>
/// Buat pembayaran QRIS untuk satu order (Blueprint Bab 7, Tahap 5):
/// charge ke Midtrans Core API, simpan baris Payment dengan URL gambar
/// QR, kembalikan ke agent supaya ditampilkan ke pelanggan. Order yang
/// sudah lunas atau dibatalkan tidak bisa dibuatkan pembayaran baru;
/// bila sudah ada pembayaran yang masih pending, pembayaran itu yang
/// dikembalikan (tidak charge dua kali).
/// </summary>
public record CreateQrisPaymentCommand(Guid OrderId) : IRequest<Result<PaymentDto>>;

public class CreateQrisPaymentCommandValidator : AbstractValidator<CreateQrisPaymentCommand>
{
    public CreateQrisPaymentCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
    }
}

public class CreateQrisPaymentCommandHandler
    : IRequestHandler<CreateQrisPaymentCommand, Result<PaymentDto>>
{
    private readonly IAppDbContext _db;
    private readonly IMidtransClient _midtrans;

    public CreateQrisPaymentCommandHandler(IAppDbContext db, IMidtransClient midtrans)
    {
        _db = db;
        _midtrans = midtrans;
    }

    public async Task<Result<PaymentDto>> Handle(
        CreateQrisPaymentCommand request, CancellationToken cancellationToken)
    {
        var order = await _db.Orders
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken);
        if (order is null)
        {
            return Result<PaymentDto>.Failure(Error.NotFound("Order tidak ditemukan."));
        }

        if (order.Status == OrderStatus.Paid)
        {
            return Result<PaymentDto>.Failure(Error.Conflict("Order sudah lunas."));
        }

        if (order.Status == OrderStatus.Cancelled)
        {
            return Result<PaymentDto>.Failure(Error.Conflict("Order sudah dibatalkan."));
        }

        var pending = await _db.Payments
            .Where(p => p.OrderId == order.Id && p.Status == PaymentStatuses.Pending)
            .OrderByDescending(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (pending is not null)
        {
            return Result<PaymentDto>.Success(PaymentDto.From(pending));
        }

        // Nomor order Midtrans unik per percobaan bayar: 8 digit pertama
        // Id order + stempel waktu, supaya percobaan kedua (setelah yang
        // pertama kedaluwarsa) tidak bentrok dengan yang pertama.
        var midtransOrderId = $"SB-{order.Id:N}"[..11]
            + "-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");

        var charge = await _midtrans.CreateQrisChargeAsync(
            midtransOrderId, order.Total, cancellationToken);
        if (!charge.IsSuccess)
        {
            return Result<PaymentDto>.Failure(charge.Error!);
        }

        var booking = await _db.Bookings
            .FirstOrDefaultAsync(b => b.OrderId == order.Id, cancellationToken);

        var payment = new Payment
        {
            OrderId = order.Id,
            BookingId = booking?.Id,
            MidtransOrderId = midtransOrderId,
            TransactionId = charge.Value!.TransactionId,
            PaymentType = "qris",
            Status = charge.Value.TransactionStatus,
            GrossAmount = order.Total,
            QrCodeUrl = charge.Value.QrCodeUrl
        };

        _db.Payments.Add(payment);
        await _db.SaveChangesAsync(cancellationToken);

        return Result<PaymentDto>.Success(PaymentDto.From(payment));
    }
}
