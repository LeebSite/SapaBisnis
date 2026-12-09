using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Payments;

/// <summary>
/// Proses notifikasi webhook Midtrans (Blueprint Bab 7, Tahap 5).
/// Dipanggil controller webhook setelah mem-parsing JSON notifikasi.
/// Alur: verifikasi signature → cari Payment lewat MidtransOrderId →
/// simpan status → bila `settlement`/`capture`, order jadi Paid,
/// booking yang terikat jadi Paid, dan kartu deal (bila ada) pindah
/// ke tahap "Lunas" dengan riwayat. Notifikasi yang sama yang datang
/// dua kali tidak mengubah apa-apa (idempotent).
/// </summary>
public record ProcessMidtransNotificationCommand(
    string MidtransOrderId,
    string? TransactionId,
    string TransactionStatus,
    string StatusCode,
    string GrossAmount,
    string SignatureKey) : IRequest<Result<PaymentDto>>;

public class ProcessMidtransNotificationCommandValidator
    : AbstractValidator<ProcessMidtransNotificationCommand>
{
    public ProcessMidtransNotificationCommandValidator()
    {
        RuleFor(x => x.MidtransOrderId).NotEmpty();
        RuleFor(x => x.TransactionStatus).NotEmpty();
        RuleFor(x => x.StatusCode).NotEmpty();
        RuleFor(x => x.GrossAmount).NotEmpty();
    }
}

public class ProcessMidtransNotificationCommandHandler
    : IRequestHandler<ProcessMidtransNotificationCommand, Result<PaymentDto>>
{
    private readonly IAppDbContext _db;
    private readonly IMidtransClient _midtrans;

    public ProcessMidtransNotificationCommandHandler(IAppDbContext db, IMidtransClient midtrans)
    {
        _db = db;
        _midtrans = midtrans;
    }

    public async Task<Result<PaymentDto>> Handle(
        ProcessMidtransNotificationCommand request, CancellationToken cancellationToken)
    {
        var signatureValid = _midtrans.VerifyNotificationSignature(
            request.MidtransOrderId, request.StatusCode, request.GrossAmount, request.SignatureKey);
        if (!signatureValid)
        {
            return Result<PaymentDto>.Failure(new Error(
                "invalid_signature", "Signature notifikasi Midtrans tidak valid.", 401));
        }

        var payment = await _db.Payments
            .FirstOrDefaultAsync(p => p.MidtransOrderId == request.MidtransOrderId, cancellationToken);
        if (payment is null)
        {
            return Result<PaymentDto>.Failure(Error.NotFound("Pembayaran tidak ditemukan."));
        }

        // Notifikasi yang sama datang dua kali (retry Midtrans):
        // bila status sudah sama, tidak ada yang diubah.
        if (payment.Status == request.TransactionStatus
            && payment.TransactionId == request.TransactionId)
        {
            return Result<PaymentDto>.Success(PaymentDto.From(payment));
        }

        payment.Status = request.TransactionStatus;
        payment.TransactionId = request.TransactionId ?? payment.TransactionId;

        var isPaid = request.TransactionStatus is PaymentStatuses.Settlement or PaymentStatuses.Capture;
        if (isPaid)
        {
            var order = await _db.Orders
                .FirstOrDefaultAsync(o => o.Id == payment.OrderId, cancellationToken);
            if (order is not null && order.Status != OrderStatus.Paid)
            {
                order.Status = OrderStatus.Paid;

                var booking = payment.BookingId is not null
                    ? await _db.Bookings.FirstOrDefaultAsync(b => b.Id == payment.BookingId.Value, cancellationToken)
                    : await _db.Bookings.FirstOrDefaultAsync(b => b.OrderId == order.Id, cancellationToken);
                if (booking is not null && booking.Status == BookingStatus.Booked)
                {
                    booking.Status = BookingStatus.Paid;
                }

                if (order.DealId is not null)
                {
                    await MoveDealToLunasAsync(order.DealId.Value, cancellationToken);
                }
            }
        }

        await _db.SaveChangesAsync(cancellationToken);

        return Result<PaymentDto>.Success(PaymentDto.From(payment));
    }

    private async Task MoveDealToLunasAsync(Guid dealId, CancellationToken cancellationToken)
    {
        var deal = await _db.Deals
            .FirstOrDefaultAsync(d => d.Id == dealId, cancellationToken);
        if (deal is null)
        {
            return;
        }

        // Tahap "Lunas" berasal dari seed default Tahap 3; bila owner
        // menghapus/mengganti labelnya, kartu tidak dipindah — order
        // tetap lunas, hanya kanban yang tidak bergerak.
        var lunasStage = await _db.PipelineStages
            .FirstOrDefaultAsync(
                s => s.Name.ToLower() == "lunas", cancellationToken);
        if (lunasStage is null || deal.PipelineStageId == lunasStage.Id)
        {
            return;
        }

        var fromStageId = deal.PipelineStageId;
        var fromStageName = (await _db.PipelineStages
            .FirstOrDefaultAsync(s => s.Id == fromStageId, cancellationToken))?.Name;
        var maxPosition = await _db.Deals
            .Where(d => d.PipelineStageId == lunasStage.Id)
            .Select(d => (int?)d.Position)
            .MaxAsync(cancellationToken) ?? -1;

        deal.PipelineStageId = lunasStage.Id;
        deal.Position = maxPosition + 1;

        _db.DealStageHistories.Add(new DealStageHistory
        {
            DealId = deal.Id,
            FromPipelineStageId = fromStageId,
            FromStageName = fromStageName,
            ToPipelineStageId = lunasStage.Id,
            ToStageName = lunasStage.Name,
            MovedByUserId = null
        });
    }
}
