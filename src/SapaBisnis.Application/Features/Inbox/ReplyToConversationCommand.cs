using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Inbox;

/// <summary>
/// Balasan agent dari inbox. Pesan dikirim dulu lewat provider WhatsApp
/// yang aktif; hanya bila provider berhasil, pesan disimpan sebagai Message
/// arah keluar (Direction Out, Sender Agent) dengan SentByUserId = agent
/// yang membalas. Bila provider gagal (mis. token ditolak, nomor di luar
/// jendela 24 jam), balasan TIDAK disimpan dan error provider dikembalikan
/// apa adanya supaya agent tahu kenapa pesan tidak terkirim.
/// Membalas percakapan yang sudah Resolved membukanya kembali (Open).
/// </summary>
public record ReplyToConversationCommand(Guid ConversationId, string Body) : IRequest<Result<ReplyResult>>;

/// <summary>Hasil balasan: pesan yang tersimpan + apakah percakapan dibuka kembali dari Resolved.</summary>
public record ReplyResult(MessageDto Message, bool WasReopened);

public class ReplyToConversationCommandValidator : AbstractValidator<ReplyToConversationCommand>
{
    public ReplyToConversationCommandValidator()
    {
        RuleFor(x => x.Body).NotEmpty().WithMessage("Isi balasan wajib diisi.");
        RuleFor(x => x.Body).MaximumLength(4000).WithMessage("Isi balasan maksimal 4000 karakter.");
    }
}

public class ReplyToConversationCommandHandler : IRequestHandler<ReplyToConversationCommand, Result<ReplyResult>>
{
    private readonly IAppDbContext _db;
    private readonly IWhatsAppProvider _provider;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeService _clock;

    public ReplyToConversationCommandHandler(
        IAppDbContext db,
        IWhatsAppProvider provider,
        ICurrentUserService currentUser,
        IDateTimeService clock)
    {
        _db = db;
        _provider = provider;
        _currentUser = currentUser;
        _clock = clock;
    }

    public async Task<Result<ReplyResult>> Handle(
        ReplyToConversationCommand request, CancellationToken cancellationToken)
    {
        var conversation = await _db.Conversations
            .Include(c => c.Contact)
            .FirstOrDefaultAsync(c => c.Id == request.ConversationId, cancellationToken);
        if (conversation is null)
        {
            return Result<ReplyResult>.Failure(Error.NotFound("Percakapan tidak ditemukan."));
        }

        var body = request.Body.Trim();
        var sent = await _provider.SendTextMessageAsync(conversation.Contact.PhoneNumber, body, cancellationToken);
        if (!sent.IsSuccess)
        {
            return Result<ReplyResult>.Failure(sent.Error!);
        }

        var now = _clock.UtcNow;
        var message = new Message
        {
            ConversationId = conversation.Id,
            Direction = MessageDirection.Out,
            Sender = MessageSender.Agent,
            Type = "text",
            Body = body,
            Provider = _provider.ProviderName,
            SentByUserId = _currentUser.UserId,
            SentAt = now,
            CreatedAt = now
        };
        _db.Messages.Add(message);

        conversation.LastMessageAt = now;
        var wasReopened = false;
        if (conversation.Status == ConversationStatus.Resolved)
        {
            conversation.Status = ConversationStatus.Open;
            wasReopened = true;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return Result<ReplyResult>.Success(new ReplyResult(MessageDto.From(message), wasReopened));
    }
}
