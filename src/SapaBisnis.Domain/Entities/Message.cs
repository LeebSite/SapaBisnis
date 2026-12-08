using SapaBisnis.Domain.Common;

namespace SapaBisnis.Domain.Entities;

public enum MessageDirection
{
    In = 0,
    Out = 1
}

public enum MessageSender
{
    Customer = 0,
    Agent = 1,
    Ai = 2
}

/// <summary>
/// Satu pesan chat. Tahap 1 hanya menyimpan pesan masuk (Direction In).
/// Pesan keluar (balasan agent/AI) ditambahkan di Tahap 2: Direction Out,
/// Sender Agent, dan SentByUserId berisi Id agent yang membalas.
/// </summary>
public class Message : BaseEntity
{
    public Guid ConversationId { get; set; }

    public Conversation Conversation { get; set; } = null!;

    public MessageDirection Direction { get; set; } = MessageDirection.In;

    public MessageSender Sender { get; set; } = MessageSender.Customer;

    /// <summary>Id agent (AppUser) pengirim balasan. Null untuk pesan masuk pelanggan.</summary>
    public Guid? SentByUserId { get; set; }

    /// <summary>Jenis pesan dari provider: "text", "image", "audio", dan lain-lain.</summary>
    public string Type { get; set; } = "text";

    /// <summary>Isi teks. Untuk pesan non-teks di Tahap 1 berisi placeholder, mis. "[Pesan image]".</summary>
    public string Body { get; set; } = string.Empty;

    /// <summary>Provider pengirim: "cloud" atau "evolution".</summary>
    public string Provider { get; set; } = "cloud";

    /// <summary>ID pesan dari provider (wamid.* / Evolution key.id). Dipakai untuk dedupe.</summary>
    public string? ExternalId { get; set; }

    public bool IsRead { get; set; }

    /// <summary>Waktu pesan menurut provider (Unix timestamp dari webhook).</summary>
    public DateTimeOffset SentAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
