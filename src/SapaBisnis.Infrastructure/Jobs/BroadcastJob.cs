using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Infrastructure.Jobs;

/// <summary>
/// Job Hangfire pengiriman satu penerima broadcast. Scope database dibuat
/// sendiri di dalam job — Hangfire menjalankan job di luar request HTTP,
/// jadi DbContext dari request tidak bisa dipakai. Bila provider gagal
/// (mis. token ditolak, nomor di luar jendela 24 jam), penerima ditandai
/// Failed beserta pesan errornya; broadcast jadi Completed saat tidak ada
/// lagi penerima Queued.
/// </summary>
public class BroadcastJob : IBroadcastJob
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<BroadcastJob> _logger;

    public BroadcastJob(IServiceScopeFactory scopes, ILogger<BroadcastJob> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    public async Task KirimKeKontakAsync(Guid broadcastId, Guid recipientId)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var provider = scope.ServiceProvider.GetRequiredService<IWhatsAppProvider>();
        var clock = scope.ServiceProvider.GetRequiredService<IDateTimeService>();

        var recipient = await db.BroadcastRecipients
            .Include(r => r.Contact)
            .Include(r => r.Broadcast)
            .FirstOrDefaultAsync(r => r.Id == recipientId && r.BroadcastId == broadcastId);
        if (recipient is null)
        {
            _logger.LogWarning("Penerima broadcast {RecipientId} tidak ditemukan.", recipientId);
            return;
        }

        // Idempotent: job yang dijalankan ulang (retry Hangfire) tidak
        // boleh mengirim pesan yang sama dua kali.
        if (recipient.Status != BroadcastRecipientStatus.Queued)
        {
            return;
        }

        var now = clock.UtcNow;
        var sent = await provider.SendTextMessageAsync(
            recipient.Contact.PhoneNumber, recipient.RenderedBody);

        if (sent.IsSuccess)
        {
            recipient.Status = BroadcastRecipientStatus.Sent;
            recipient.SentAt = now;
            recipient.Broadcast.SentCount++;
        }
        else
        {
            recipient.Status = BroadcastRecipientStatus.Failed;
            recipient.ErrorMessage = sent.Error?.Message;
            recipient.Broadcast.FailedCount++;
            _logger.LogWarning(
                "Broadcast {BroadcastId} gagal ke {Phone}: {Error}",
                broadcastId, recipient.Contact.PhoneNumber, sent.Error?.Message);
        }

        // Simpan dulu status penerima ini: query antrean di bawah membaca
        // database, jadi tanpa simpan penerima terakhir selalu terlihat
        // masih Queued dan broadcast tidak pernah jadi Completed.
        await db.SaveChangesAsync();

        var masihAntre = await db.BroadcastRecipients.AnyAsync(
            r => r.BroadcastId == broadcastId && r.Status == BroadcastRecipientStatus.Queued);
        if (!masihAntre && recipient.Broadcast.Status == BroadcastStatus.Sending)
        {
            recipient.Broadcast.Status = BroadcastStatus.Completed;
            await db.SaveChangesAsync();
        }
    }
}
