using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Common.WhatsApp;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Contacts;

/// <summary>
/// Buat kontak manual (mis. dari nomor yang dicatat di toko).
/// Nomor dinormalisasi seperti pesan masuk Tahap 1 ("+62 812-..." →
/// "62812...") dan harus unik — nomor yang sama dengan kontak yang
/// sudah ada ditolak 409. Sumber default "manual"; webhook mengisi
/// "cloud"/"evolution" sendiri.
/// </summary>
public record CreateContactCommand(
    string PhoneNumber,
    string? Name,
    string? Source,
    bool OptInBroadcast,
    IReadOnlyList<string>? Labels) : IRequest<Result<ContactDto>>;

public class CreateContactCommandValidator : AbstractValidator<CreateContactCommand>
{
    public CreateContactCommandValidator()
    {
        RuleFor(x => x.PhoneNumber).NotEmpty().WithMessage("Nomor WhatsApp wajib diisi.");
        RuleFor(x => x.PhoneNumber).MaximumLength(30).WithMessage("Nomor WhatsApp maksimal 30 karakter.");
        RuleFor(x => x.Name).MaximumLength(200).WithMessage("Nama maksimal 200 karakter.");
        RuleFor(x => x.Source).MaximumLength(20).WithMessage("Sumber maksimal 20 karakter.");
        RuleForEach(x => x.Labels).MaximumLength(50).WithMessage("Label maksimal 50 karakter.");
    }
}

public class CreateContactCommandHandler : IRequestHandler<CreateContactCommand, Result<ContactDto>>
{
    private readonly IAppDbContext _db;

    public CreateContactCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<ContactDto>> Handle(
        CreateContactCommand request, CancellationToken cancellationToken)
    {
        var phone = WhatsAppPhone.Normalize(request.PhoneNumber);
        if (string.IsNullOrEmpty(phone))
        {
            return Result<ContactDto>.Failure(Error.Validation("Nomor WhatsApp tidak valid."));
        }

        if (await _db.Contacts.AnyAsync(c => c.PhoneNumber == phone, cancellationToken))
        {
            return Result<ContactDto>.Failure(Error.Conflict("Nomor WhatsApp sudah terdaftar sebagai kontak."));
        }

        var contact = new Contact
        {
            PhoneNumber = phone,
            Name = string.IsNullOrWhiteSpace(request.Name) ? null : request.Name.Trim(),
            Source = string.IsNullOrWhiteSpace(request.Source) ? "manual" : request.Source.Trim(),
            OptInBroadcast = request.OptInBroadcast,
            Labels = ContactMapper.BersihkanLabels(request.Labels)
                .Select(l => new ContactLabel { Label = l })
                .ToList()
        };
        _db.Contacts.Add(contact);
        await _db.SaveChangesAsync(cancellationToken);

        return Result<ContactDto>.Success(ContactDto.From(contact));
    }
}
