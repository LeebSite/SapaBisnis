using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Common.WhatsApp;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.WhatsApp;

/// <summary>
/// Satu pesan WhatsApp masuk dari provider mana pun (Cloud / Evolution).
/// Handler mencari atau membuat Contact + Conversation, menyimpan Message,
/// dan menolak duplikat berdasarkan ID pesan dari provider (idempotent —
/// Meta/Evolution mengirim ulang webhook bila responsnya bukan 200).
/// </summary>
public record ProcessIncomingWhatsAppMessageCommand(
    string Provider,
    string? ExternalMessageId,
    string FromPhoneNumber,
    string? SenderName,
    string Body,
    string MessageType,
    DateTimeOffset SentAt) : IRequest<Result<IncomingMessageDto>>;

public record IncomingMessageDto(
    Guid ConversationId,
    Guid MessageId,
    string PhoneNumber,
    string? ContactName,
    string Body,
    string MessageType,
    DateTimeOffset SentAt,
    bool AiEnabled,
    /// <summary>False bila pesan ini duplikat webhook yang sudah tersimpan — AI tidak boleh membalas dua kali.</summary>
    bool IsNew);

public class ProcessIncomingWhatsAppMessageHandler
    : IRequestHandler<ProcessIncomingWhatsAppMessageCommand, Result<IncomingMessageDto>>
{
    private readonly IAppDbContext _db;
    private readonly IDateTimeService _clock;

    public ProcessIncomingWhatsAppMessageHandler(IAppDbContext db, IDateTimeService clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<Result<IncomingMessageDto>> Handle(
        ProcessIncomingWhatsAppMessageCommand request, CancellationToken cancellationToken)
    {
        var phone = WhatsAppPhone.Normalize(request.FromPhoneNumber);
        if (string.IsNullOrEmpty(phone))
        {
            return Result<IncomingMessageDto>.Failure(Error.Validation("Nomor pengirim tidak valid."));
        }

        if (string.IsNullOrWhiteSpace(request.Body))
        {
            return Result<IncomingMessageDto>.Failure(Error.Validation("Isi pesan kosong."));
        }

        // Dedupe: webhook yang dikirim ulang tidak boleh menyimpan pesan ganda.
        if (!string.IsNullOrEmpty(request.ExternalMessageId))
        {
            var existing = await _db.Messages
                .FirstOrDefaultAsync(
                    m => m.Provider == request.Provider && m.ExternalId == request.ExternalMessageId,
                    cancellationToken);
            if (existing is not null)
            {
                var existingConversation = await _db.Conversations
                    .FirstOrDefaultAsync(c => c.Id == existing.ConversationId, cancellationToken);
                var existingContact = existingConversation is null
                    ? null
                    : await _db.Contacts.FirstOrDefaultAsync(c => c.Id == existingConversation.ContactId, cancellationToken);
                return Result<IncomingMessageDto>.Success(new IncomingMessageDto(
                    existing.ConversationId, existing.Id, phone,
                    existingContact?.Name, existing.Body, existing.Type, existing.SentAt,
                    existingConversation?.AiEnabled ?? false, IsNew: false));
            }
        }

        var now = _clock.UtcNow;

        var contact = await _db.Contacts.FirstOrDefaultAsync(c => c.PhoneNumber == phone, cancellationToken);
        if (contact is null)
        {
            contact = new Contact
            {
                PhoneNumber = phone,
                Name = string.IsNullOrWhiteSpace(request.SenderName) ? null : request.SenderName.Trim(),
                Source = request.Provider,
                LastSeenAt = now
            };
            _db.Contacts.Add(contact);
        }
        else
        {
            contact.LastSeenAt = now;
            if (string.IsNullOrWhiteSpace(contact.Name) && !string.IsNullOrWhiteSpace(request.SenderName))
            {
                contact.Name = request.SenderName.Trim();
            }
        }

        var conversation = await _db.Conversations
            .Where(c => c.ContactId == contact.Id && c.Status != ConversationStatus.Resolved)
            .OrderByDescending(c => c.LastMessageAt ?? c.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (conversation is null)
        {
            conversation = new Conversation { Contact = contact, Status = ConversationStatus.Open };
            _db.Conversations.Add(conversation);
        }

        var message = new Message
        {
            Conversation = conversation,
            Direction = MessageDirection.In,
            Sender = MessageSender.Customer,
            Type = request.MessageType,
            Body = request.Body,
            Provider = request.Provider,
            ExternalId = request.ExternalMessageId,
            SentAt = request.SentAt,
            CreatedAt = now
        };
        _db.Messages.Add(message);

        conversation.LastMessageAt = request.SentAt;

        await _db.SaveChangesAsync(cancellationToken);

        return Result<IncomingMessageDto>.Success(new IncomingMessageDto(
            conversation.Id, message.Id, phone, contact.Name, message.Body, message.Type, message.SentAt,
            conversation.AiEnabled, IsNew: true));
    }
}
