using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Features.AiAgent;

namespace SapaBisnis.Infrastructure.Jobs;

/// <summary>
/// Job Hangfire balasan AI: menjalankan
/// <see cref="HandleAiAutoReplyCommand"/> di scope baru, lalu menyiarkan
/// pesan AI (dan handoff, bila terjadi) lewat SignalR supaya inbox semua
/// agent yang online ikut berubah tanpa refresh.
/// </summary>
public class AiReplyJob : IAiReplyJob
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<AiReplyJob> _logger;

    public AiReplyJob(IServiceScopeFactory scopes, ILogger<AiReplyJob> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    public async Task BalasAsync(Guid conversationId, Guid messageId)
    {
        using var scope = _scopes.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var notifier = scope.ServiceProvider.GetRequiredService<IInboxNotifier>();

        var result = await sender.Send(new HandleAiAutoReplyCommand(conversationId, messageId));
        if (!result.IsSuccess)
        {
            _logger.LogWarning(
                "Balasan AI percakapan {ConversationId} gagal: {Error}",
                conversationId, result.Error?.Message);
            return;
        }

        if (result.Value?.Message is not null)
        {
            await notifier.BroadcastAsync("MessageSent", result.Value.Message);
        }

        if (result.Value?.WasHandoff == true)
        {
            await notifier.BroadcastAsync("AiHandoff", new
            {
                conversationId,
                reason = result.Value.HandoffReason
            });
        }
    }
}
