using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Common.WhatsApp;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Contacts;

/// <summary>
/// Ubah kontak. Nomor boleh diganti selama tidak bentrok dengan kontak
/// lain (409). Label diganti seluruhnya: kirim daftar baru, atau null
/// bila label tidak diubah; kirim daftar kosong untuk menghapus semua
/// label. Nama boleh dikosongkan (null).
/// </summary>
public record UpdateContactCommand(
    Guid Id,
    string PhoneNumber,
    string? Name,
    string? Source,
    bool OptInBroadcast,
    IReadOnlyList<string>? Labels) : IRequest<Result<ContactDto>>;

public class UpdateContactCommandValidator : AbstractValidator<UpdateContactCommand>
{
    public UpdateContactCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.PhoneNumber).NotEmpty().WithMessage("Nomor WhatsApp wajib diisi.");
        RuleFor(x => x.PhoneNumber).MaximumLength(30).WithMessage("Nomor WhatsApp maksimal 30 karakter.");
        RuleFor(x => x.Name).MaximumLength(200).WithMessage("Nama maksimal 200 karakter.");
        RuleFor(x => x.Source).MaximumLength(20).WithMessage("Sumber maksimal 20 karakter.");
        RuleForEach(x => x.Labels).MaximumLength(50).WithMessage("Label maksimal 50 karakter.");
    }
}

public class UpdateContactCommandHandler : IRequestHandler<UpdateContactCommand, Result<ContactDto>>
{
    private readonly IAppDbContext _db;

    public UpdateContactCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<ContactDto>> Handle(
        UpdateContactCommand request, CancellationToken cancellationToken)
    {
        var contact = await _db.Contacts
            .Include(c => c.Labels)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (contact is null)
        {
            return Result<ContactDto>.Failure(Error.NotFound("Kontak tidak ditemukan."));
        }

        var phone = WhatsAppPhone.Normalize(request.PhoneNumber);
        if (string.IsNullOrEmpty(phone))
        {
            return Result<ContactDto>.Failure(Error.Validation("Nomor WhatsApp tidak valid."));
        }

        if (await _db.Contacts.AnyAsync(
                c => c.Id != request.Id && c.PhoneNumber == phone, cancellationToken))
        {
            return Result<ContactDto>.Failure(Error.Conflict("Nomor WhatsApp sudah dipakai kontak lain."));
        }

        contact.PhoneNumber = phone;
        contact.Name = string.IsNullOrWhiteSpace(request.Name) ? null : request.Name.Trim();
        contact.Source = string.IsNullOrWhiteSpace(request.Source) ? "manual" : request.Source.Trim();
        contact.OptInBroadcast = request.OptInBroadcast;

        if (request.Labels is not null)
        {
            _db.ContactLabels.RemoveRange(contact.Labels);
            contact.Labels = ContactMapper.BersihkanLabels(request.Labels)
                .Select(l => new ContactLabel { ContactId = contact.Id, Label = l })
                .ToList();
        }

        await _db.SaveChangesAsync(cancellationToken);

        var conversationCount = await _db.Conversations.CountAsync(c => c.ContactId == contact.Id, cancellationToken);
        var dealCount = await _db.Deals.CountAsync(d => d.ContactId == contact.Id, cancellationToken);
        return Result<ContactDto>.Success(ContactDto.From(contact, conversationCount, dealCount));
    }
}
