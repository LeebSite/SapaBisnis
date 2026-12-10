using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Common.Options;
using SapaBisnis.Application.Features.Inbox;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.AiAgent;

/// <summary>Hasil auto-reply AI: pesan AI yang tersimpan + apakah terjadi handoff.</summary>
public record AiAutoReplyResult(MessageDto? Message, bool WasHandoff, string? HandoffReason);

/// <summary>
/// Balasan otomatis AI untuk satu pesan masuk (Blueprint Bab 7, Tahap 6).
/// Dijalankan sebagai job latar (Hangfire) supaya webhook tetap cepat.
/// Alur: AI menyusun balasan (FAQ / katalog / slot / handoff) → pesan
/// dikirim dulu lewat provider → hanya bila terkirim, pesan disimpan
/// sebagai Message arah keluar (Sender Ai). Bila handoff, mode AI
/// percakapan dimatikan, status jadi Pending, dan catatan internal
/// ditambahkan supaya agent tahu kenapa AI menyerahkan.
/// </summary>
public record HandleAiAutoReplyCommand(Guid ConversationId, Guid MessageId) : IRequest<Result<AiAutoReplyResult>>;

public class HandleAiAutoReplyCommandHandler
    : IRequestHandler<HandleAiAutoReplyCommand, Result<AiAutoReplyResult>>
{
    private const string PesanHandoff =
        "Baik, saya sambungkan ke admin kami ya. Mohon tunggu sebentar — admin akan segera membantu.";

    private readonly IAppDbContext _db;
    private readonly IAiAgentService _ai;
    private readonly IWhatsAppProvider _provider;
    private readonly IDateTimeService _clock;
    private readonly AiOptions _options;
    private readonly ILogger<HandleAiAutoReplyCommandHandler> _logger;

    public HandleAiAutoReplyCommandHandler(
        IAppDbContext db,
        IAiAgentService ai,
        IWhatsAppProvider provider,
        IDateTimeService clock,
        IOptions<AiOptions> options,
        ILogger<HandleAiAutoReplyCommandHandler> logger)
    {
        _db = db;
        _ai = ai;
        _provider = provider;
        _clock = clock;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<Result<AiAutoReplyResult>> Handle(
        HandleAiAutoReplyCommand request, CancellationToken cancellationToken)
    {
        // Saklar darurat (Ai:Enabled = false): AI mati total, semua
        // percakapan ditangani manusia.
        if (!_options.Enabled)
        {
            return Result<AiAutoReplyResult>.Success(new AiAutoReplyResult(null, false, null));
        }

        var conversation = await _db.Conversations
            .Include(c => c.Contact)
            .FirstOrDefaultAsync(c => c.Id == request.ConversationId, cancellationToken);
        if (conversation is null)
        {
            return Result<AiAutoReplyResult>.Success(new AiAutoReplyResult(null, false, null));
        }

        var message = await _db.Messages
            .FirstOrDefaultAsync(m => m.Id == request.MessageId, cancellationToken);
        if (message is null || message.Direction != MessageDirection.In || !conversation.AiEnabled)
        {
            return Result<AiAutoReplyResult>.Success(new AiAutoReplyResult(null, false, null));
        }

        var reply = await _ai.BalasAsync(conversation.Id, message.Body, cancellationToken);

        var handoff = reply.ShouldHandoff;
        string teksBalasan;
        if (handoff || string.IsNullOrWhiteSpace(reply.Text))
        {
            // AI tidak menghasilkan teks (atau di luar cakupan) → handoff.
            handoff = true;
            teksBalasan = PesanHandoff;
        }
        else
        {
            teksBalasan = reply.Text.Trim();
            var batas = _options.MaxReplyLength <= 0 ? 1000 : _options.MaxReplyLength;
            if (teksBalasan.Length > batas)
            {
                teksBalasan = teksBalasan[..Math.Max(0, batas - 1)] + "…";
            }
        }

        // Kirim dulu lewat provider; bila gagal, jangan simpan pesan dan
        // jangan matikan AI — pesan berikutnya akan mencoba lagi.
        var sent = await _provider.SendTextMessageAsync(
            conversation.Contact.PhoneNumber, teksBalasan, cancellationToken);
        if (!sent.IsSuccess)
        {
            _logger.LogWarning(
                "Balasan AI ke {Phone} gagal: {Error}",
                conversation.Contact.PhoneNumber, sent.Error?.Message);
            return Result<AiAutoReplyResult>.Success(new AiAutoReplyResult(null, false, null));
        }

        var now = _clock.UtcNow;
        var aiMessage = new Message
        {
            ConversationId = conversation.Id,
            Direction = MessageDirection.Out,
            Sender = MessageSender.Ai,
            Type = "text",
            Body = teksBalasan,
            Provider = _provider.ProviderName,
            SentAt = now,
            CreatedAt = now
        };
        _db.Messages.Add(aiMessage);
        conversation.LastMessageAt = now;

        if (handoff)
        {
            conversation.AiEnabled = false;
            if (conversation.Status == ConversationStatus.Open)
            {
                conversation.Status = ConversationStatus.Pending;
            }

            _db.ConversationNotes.Add(new ConversationNote
            {
                ConversationId = conversation.Id,
                Body = "AI menyerahkan ke manusia: " + (reply.HandoffReason ?? "di luar cakupan AI."),
                CreatedByUserId = null
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return Result<AiAutoReplyResult>.Success(
            new AiAutoReplyResult(MessageDto.From(aiMessage), handoff, reply.HandoffReason));
    }
}
