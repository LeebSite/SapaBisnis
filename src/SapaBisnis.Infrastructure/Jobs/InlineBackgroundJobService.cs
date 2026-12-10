using Microsoft.Extensions.DependencyInjection;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Infrastructure.Jobs;

namespace SapaBisnis.Infrastructure.Jobs;

/// <summary>
/// Antrean pekerjaan latar inline: job langsung dijalankan di scope baru,
/// tanpa Hangfire. Dipakai integration test (supaya hasil kirim bisa
/// diperiksa langsung setelah request) dan saat `Hangfire:Enabled = false`.
/// Jeda antrean diabaikan — JANGAN dipakai di produksi untuk broadcast
/// besar, karena request pengirim akan menunggu seluruh pengiriman.
/// </summary>
public class InlineBackgroundJobService : IBackgroundJobService
{
    private readonly IServiceScopeFactory _scopes;

    public InlineBackgroundJobService(IServiceScopeFactory scopes)
    {
        _scopes = scopes;
    }

    public async Task EnqueueBroadcastRecipientAsync(
        Guid broadcastId,
        Guid recipientId,
        TimeSpan delay,
        CancellationToken cancellationToken = default)
    {
        using var scope = _scopes.CreateScope();
        var job = scope.ServiceProvider.GetRequiredService<IBroadcastJob>();
        await job.KirimKeKontakAsync(broadcastId, recipientId);
    }

    public async Task EnqueueAiReplyAsync(
        Guid conversationId,
        Guid messageId,
        CancellationToken cancellationToken = default)
    {
        using var scope = _scopes.CreateScope();
        var job = scope.ServiceProvider.GetRequiredService<IAiReplyJob>();
        await job.BalasAsync(conversationId, messageId);
    }
}
