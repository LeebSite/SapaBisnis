namespace SapaBisnis.Application.Common.Interfaces;

/// <summary>
/// Siaran realtime ke inbox tim (SignalR). Didefinisikan di Application
/// supaya job latar di Infrastructure bisa menyiarkan tanpa bergantung
/// ke proyek Api — implementasinya di Api memakai hub SignalR.
/// </summary>
public interface IInboxNotifier
{
    /// <summary>Siarkan satu event ke semua client inbox yang terhubung.</summary>
    Task BroadcastAsync(string eventName, object? payload, CancellationToken cancellationToken = default);
}
