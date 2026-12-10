using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Common.Options;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Broadcasts;

/// <summary>
/// Mulai kirim broadcast draft: status jadi Sending, lalu setiap penerima
/// diantrekan ke Hangfire dengan jeda antar pesan sesuai
/// `Broadcast:MessagesPerMinute` (batas laju anti-spam). Job Hangfire
/// mengerjakan kirim per kontak dan memperbarui statusnya; broadcast
/// jadi Completed saat tidak ada lagi penerima Queued.
/// </summary>
public record SendBroadcastCommand(Guid BroadcastId) : IRequest<Result<BroadcastDto>>;

public class SendBroadcastCommandHandler
    : IRequestHandler<SendBroadcastCommand, Result<BroadcastDto>>
{
    private readonly IAppDbContext _db;
    private readonly IBackgroundJobService _jobs;
    private readonly BroadcastOptions _options;
    private readonly IDateTimeService _clock;

    public SendBroadcastCommandHandler(
        IAppDbContext db,
        IBackgroundJobService jobs,
        IOptions<BroadcastOptions> options,
        IDateTimeService clock)
    {
        _db = db;
        _jobs = jobs;
        _options = options.Value;
        _clock = clock;
    }

    public async Task<Result<BroadcastDto>> Handle(
        SendBroadcastCommand request, CancellationToken cancellationToken)
    {
        var broadcast = await _db.Broadcasts
            .Include(b => b.MessageTemplate)
            .Include(b => b.Recipients)
            .FirstOrDefaultAsync(b => b.Id == request.BroadcastId, cancellationToken);
        if (broadcast is null)
        {
            return Result<BroadcastDto>.Failure(Error.NotFound("Broadcast tidak ditemukan."));
        }

        if (broadcast.Status != BroadcastStatus.Draft)
        {
            return Result<BroadcastDto>.Failure(Error.Conflict(
                $"Broadcast sudah {broadcast.Status}, tidak bisa dikirim ulang."));
        }

        broadcast.Status = BroadcastStatus.Sending;
        broadcast.SentAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        // Jeda antar pesan = 60 detik / pesan-per-menit, supaya nomor
        // tidak dibatasi Meta karena kirim terlalu rapat.
        var perMinute = _options.MessagesPerMinute <= 0 ? 20 : _options.MessagesPerMinute;
        var jedaDetik = 60.0 / perMinute;
        var antrean = broadcast.Recipients
            .Where(r => r.Status == BroadcastRecipientStatus.Queued)
            .OrderBy(r => r.CreatedAt)
            .ToList();

        for (var i = 0; i < antrean.Count; i++)
        {
            await _jobs.EnqueueBroadcastRecipientAsync(
                broadcast.Id,
                antrean[i].Id,
                TimeSpan.FromSeconds(i * jedaDetik),
                cancellationToken);
        }

        return Result<BroadcastDto>.Success(BroadcastDto.From(broadcast));
    }
}

/// <summary>Batalkan broadcast draft — penerima yang sudah diantrekan tidak jadi dikirim.</summary>
public record CancelBroadcastCommand(Guid BroadcastId) : IRequest<Result<BroadcastDto>>;

public class CancelBroadcastCommandHandler
    : IRequestHandler<CancelBroadcastCommand, Result<BroadcastDto>>
{
    private readonly IAppDbContext _db;

    public CancelBroadcastCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<BroadcastDto>> Handle(
        CancelBroadcastCommand request, CancellationToken cancellationToken)
    {
        var broadcast = await _db.Broadcasts
            .Include(b => b.MessageTemplate)
            .FirstOrDefaultAsync(b => b.Id == request.BroadcastId, cancellationToken);
        if (broadcast is null)
        {
            return Result<BroadcastDto>.Failure(Error.NotFound("Broadcast tidak ditemukan."));
        }

        if (broadcast.Status != BroadcastStatus.Draft)
        {
            return Result<BroadcastDto>.Failure(Error.Conflict(
                $"Broadcast sudah {broadcast.Status}, tidak bisa dibatalkan."));
        }

        broadcast.Status = BroadcastStatus.Cancelled;
        await _db.SaveChangesAsync(cancellationToken);
        return Result<BroadcastDto>.Success(BroadcastDto.From(broadcast));
    }
}
