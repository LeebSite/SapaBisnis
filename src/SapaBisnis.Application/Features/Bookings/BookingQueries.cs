using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Bookings;

/// <summary>
/// Daftar booking, terbaru dulu. Bisa disaring per kontak, per resource,
/// per status (Booked / Paid / Cancelled), dan per tanggal
/// (`date` = slot yang bersinggungan dengan tanggal itu, WIB).
/// </summary>
public record ListBookingsQuery(
    PaginationParams Params,
    Guid? ContactId,
    string? Resource,
    string? Status,
    DateOnly? Date) : IRequest<Result<PagedResult<BookingDto>>>;

public class ListBookingsQueryHandler
    : IRequestHandler<ListBookingsQuery, Result<PagedResult<BookingDto>>>
{
    private readonly IAppDbContext _db;

    public ListBookingsQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<PagedResult<BookingDto>>> Handle(
        ListBookingsQuery request, CancellationToken cancellationToken)
    {
        var p = request.Params;
        var query = _db.Bookings
            .Include(b => b.Contact)
            .Include(b => b.CatalogItem)
            .AsQueryable();

        if (request.ContactId is not null)
        {
            query = query.Where(b => b.ContactId == request.ContactId.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Resource))
        {
            var resource = request.Resource.Trim();
            query = query.Where(b => b.Resource == resource);
        }

        if (!string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse<BookingStatus>(request.Status, ignoreCase: true, out var status))
        {
            query = query.Where(b => b.Status == status);
        }

        if (request.Date is not null)
        {
            var awal = request.Date.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            var akhir = request.Date.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            var awalOffset = new DateTimeOffset(awal);
            var akhirOffset = new DateTimeOffset(akhir);
            query = query.Where(b => b.StartAt < akhirOffset && b.EndAt > awalOffset);
        }

        query = query.OrderBy(b => b.StartAt);

        var total = await query.CountAsync(cancellationToken);
        var entities = await query
            .Skip((p.Page - 1) * p.PageSize)
            .Take(p.PageSize)
            .ToListAsync(cancellationToken);

        return Result<PagedResult<BookingDto>>.Success(
            new PagedResult<BookingDto>(
                entities.Select(BookingDto.From).ToList(),
                total, p.Page, p.PageSize));
    }
}

/// <summary>Detail satu booking.</summary>
public record GetBookingQuery(Guid Id) : IRequest<Result<BookingDto>>;

public class GetBookingQueryHandler
    : IRequestHandler<GetBookingQuery, Result<BookingDto>>
{
    private readonly IAppDbContext _db;

    public GetBookingQueryHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<BookingDto>> Handle(
        GetBookingQuery request, CancellationToken cancellationToken)
    {
        var booking = await _db.Bookings
            .Include(b => b.Contact)
            .Include(b => b.CatalogItem)
            .FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken);
        if (booking is null)
        {
            return Result<BookingDto>.Failure(Error.NotFound("Booking tidak ditemukan."));
        }

        return Result<BookingDto>.Success(BookingDto.From(booking));
    }
}

/// <summary>
/// Batalkan booking. Hanya booking yang masih Booked yang bisa
/// dibatalkan; booking yang sudah Paid tidak bisa dibatalkan dari sini.
/// </summary>
public record CancelBookingCommand(Guid Id) : IRequest<Result<BookingDto>>;

public class CancelBookingCommandHandler
    : IRequestHandler<CancelBookingCommand, Result<BookingDto>>
{
    private readonly IAppDbContext _db;

    public CancelBookingCommandHandler(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<Result<BookingDto>> Handle(
        CancelBookingCommand request, CancellationToken cancellationToken)
    {
        var booking = await _db.Bookings
            .Include(b => b.Contact)
            .Include(b => b.CatalogItem)
            .FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken);
        if (booking is null)
        {
            return Result<BookingDto>.Failure(Error.NotFound("Booking tidak ditemukan."));
        }
        if (booking.Status == BookingStatus.Paid)
        {
            return Result<BookingDto>.Failure(Error.Conflict("Booking yang sudah dibayar tidak bisa dibatalkan."));
        }
        if (booking.Status == BookingStatus.Cancelled)
        {
            return Result<BookingDto>.Failure(Error.Conflict("Booking sudah dibatalkan."));
        }

        booking.Status = BookingStatus.Cancelled;
        await _db.SaveChangesAsync(cancellationToken);

        return Result<BookingDto>.Success(BookingDto.From(booking));
    }
}
