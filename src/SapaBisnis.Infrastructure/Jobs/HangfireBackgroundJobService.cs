using Hangfire;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Infrastructure.Jobs;

namespace SapaBisnis.Infrastructure.Jobs;

/// <summary>
/// Antrean pekerjaan latar berbasis Hangfire (produksi). Job dijadwalkan
/// lewat <see cref="IBackgroundJobClient"/>; Hangfire menyimpannya di
/// PostgreSQL sehingga antrean selamat dari restart aplikasi.
/// </summary>
public class HangfireBackgroundJobService : IBackgroundJobService
{
    private readonly IBackgroundJobClient _jobs;

    public HangfireBackgroundJobService(IBackgroundJobClient jobs)
    {
        _jobs = jobs;
    }

    public Task EnqueueBroadcastRecipientAsync(
        Guid broadcastId,
        Guid recipientId,
        TimeSpan delay,
        CancellationToken cancellationToken = default)
    {
        _jobs.Schedule<IBroadcastJob>(
            job => job.KirimKeKontakAsync(broadcastId, recipientId),
            delay);
        return Task.CompletedTask;
    }

    public Task EnqueueAiReplyAsync(
        Guid conversationId,
        Guid messageId,
        CancellationToken cancellationToken = default)
    {
        _jobs.Enqueue<IAiReplyJob>(job => job.BalasAsync(conversationId, messageId));
        return Task.CompletedTask;
    }
}
