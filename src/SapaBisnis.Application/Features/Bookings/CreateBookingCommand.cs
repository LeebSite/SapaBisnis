using System.Data;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Bookings;

/// <summary>
/// Buat slot booking (Blueprint Bab 7, Tahap 4): satu kontak memesan
/// satu resource pada rentang waktu. Anti double booking: cek konflik
/// slot dan simpan booking dilakukan di dalam satu transaksi
/// Serializable — dua booking bersamaan di resource dan rentang waktu
/// yang sama tidak bisa sama-sama berhasil (yang kedua ditolak 409).
/// Batasan: tidak ada unique constraint database per jam; perlindungan
/// sepenuhnya bergantung pada transaksi ini. Di database InMemory
/// (test), transaksi bersifat no-op sehingga dua request bersamaan
/// di test tidak bisa diuji seperti di PostgreSQL.
/// </summary>
public record CreateBookingCommand(
    Guid ContactId,
    Guid? CatalogItemId,
    string Resource,
    DateTimeOffset StartAt,
    DateTimeOffset EndAt,
    string? Notes,
    Guid? OrderId) : IRequest<Result<BookingDto>>;

public class CreateBookingCommandValidator : AbstractValidator<CreateBookingCommand>
{
    public CreateBookingCommandValidator()
    {
        RuleFor(x => x.ContactId).NotEmpty();
        RuleFor(x => x.Resource).NotEmpty().WithMessage("Resource booking wajib diisi.");
        RuleFor(x => x.Resource).MaximumLength(200).WithMessage("Resource maksimal 200 karakter.");
        RuleFor(x => x.EndAt).GreaterThan(x => x.StartAt).WithMessage("Waktu selesai harus setelah waktu mulai.");
        RuleFor(x => x.Notes).MaximumLength(2000).WithMessage("Catatan maksimal 2000 karakter.");
    }
}

public class CreateBookingCommandHandler
    : IRequestHandler<CreateBookingCommand, Result<BookingDto>>
{
    private readonly IAppDbContext _db;

    public CreateBookingCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<BookingDto>> Handle(
        CreateBookingCommand request, CancellationToken cancellationToken)
    {
        var contact = await _db.Contacts
            .FirstOrDefaultAsync(c => c.Id == request.ContactId, cancellationToken);
        if (contact is null)
        {
            return Result<BookingDto>.Failure(Error.NotFound("Kontak tidak ditemukan."));
        }

        if (request.CatalogItemId is not null)
        {
            var itemExists = await _db.CatalogItems
                .AnyAsync(i => i.Id == request.CatalogItemId.Value, cancellationToken);
            if (!itemExists)
            {
                return Result<BookingDto>.Failure(Error.NotFound("Item katalog tidak ditemukan."));
            }
        }

        if (request.OrderId is not null)
        {
            var orderExists = await _db.Orders
                .AnyAsync(o => o.Id == request.OrderId.Value, cancellationToken);
            if (!orderExists)
            {
                return Result<BookingDto>.Failure(Error.NotFound("Order tidak ditemukan."));
            }
        }

        var resource = request.Resource.Trim();
        await using var tx = await _db.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);

        // Dua booking aktif bentrok bila rentangnya saling tumpang:
        // (mulai lama < selesai baru) DAN (selesai lama > mulai baru).
        var bentrok = await _db.Bookings.AnyAsync(b =>
            b.Resource == resource
            && b.Status != BookingStatus.Cancelled
            && b.StartAt < request.EndAt
            && b.EndAt > request.StartAt, cancellationToken);
        if (bentrok)
        {
            await tx.RollbackAsync(cancellationToken);
            return Result<BookingDto>.Failure(Error.Conflict(
                $"Slot {resource} pada waktu tersebut sudah dibooking."));
        }

        var booking = new Booking
        {
            ContactId = request.ContactId,
            CatalogItemId = request.CatalogItemId,
            Resource = resource,
            StartAt = request.StartAt,
            EndAt = request.EndAt,
            Notes = request.Notes?.Trim(),
            OrderId = request.OrderId,
            Status = BookingStatus.Booked
        };
        _db.Bookings.Add(booking);
        await _db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        var dibuat = await _db.Bookings
            .Include(b => b.Contact)
            .Include(b => b.CatalogItem)
            .FirstAsync(b => b.Id == booking.Id, cancellationToken);
        return Result<BookingDto>.Success(BookingDto.From(dibuat));
    }
}
