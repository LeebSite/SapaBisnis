using SapaBisnis.Domain.Common;

namespace SapaBisnis.Domain.Entities;

/// <summary>Status broadcast Tahap 6: dibuat sebagai Draft, lalu Sending
/// saat job Hangfire mulai mengirim, dan Completed bila semua penerima
/// sudah berstatus Sent atau Failed.</summary>
public enum BroadcastStatus
{
    Draft = 0,
    Sending = 1,
    Completed = 2,
    Cancelled = 3
}

/// <summary>Status kirim per kontak (Blueprint Bab 4, Tahap 6):
/// broadcast tercatat terkirim / gagal per kontak.</summary>
public enum BroadcastRecipientStatus
{
    Queued = 0,
    Sent = 1,
    Failed = 2
}

/// <summary>
/// Satu broadcast (Blueprint Bab 7, Tahap 6): satu template dikirim ke
/// kontak-kontak yang opt-in (`Contact.OptInBroadcast = true`), boleh
/// disaring per label kontak. Anti-spam v1: hanya opt-in, laju kirim
/// dibatasi lewat `Broadcast:MessagesPerMinute`, dan pengiriman berjalan
/// lewat antrean Hangfire supaya satu broadcast besar tidak menahan request.
/// </summary>
public class Broadcast : AuditableEntity
{
    public Guid MessageTemplateId { get; set; }

    public MessageTemplate MessageTemplate { get; set; } = null!;

    public BroadcastStatus Status { get; set; } = BroadcastStatus.Draft;

    /// <summary>Label kontak target, mis. "vip". Null = semua kontak opt-in.</summary>
    public string? TargetLabel { get; set; }

    /// <summary>Jumlah penerima saat broadcast dibuat (snapshot target opt-in).</summary>
    public int TotalRecipients { get; set; }

    public int SentCount { get; set; }

    public int FailedCount { get; set; }

    public DateTimeOffset? SentAt { get; set; }

    public ICollection<BroadcastRecipient> Recipients { get; set; } = new List<BroadcastRecipient>();
}

/// <summary>
/// Satu penerima broadcast: kontak + isi pesan yang sudah di-render
/// (placeholder {{nama}}/{{nomor}} diganti) + hasil kirimnya.
/// </summary>
public class BroadcastRecipient : AuditableEntity
{
    public Guid BroadcastId { get; set; }

    public Broadcast Broadcast { get; set; } = null!;

    public Guid ContactId { get; set; }

    public Contact Contact { get; set; } = null!;

    /// <summary>Isi pesan setelah placeholder diganti dengan data kontak ini.</summary>
    public string RenderedBody { get; set; } = string.Empty;

    public BroadcastRecipientStatus Status { get; set; } = BroadcastRecipientStatus.Queued;

    /// <summary>Pesan error provider bila gagal terkirim.</summary>
    public string? ErrorMessage { get; set; }

    public DateTimeOffset? SentAt { get; set; }
}
