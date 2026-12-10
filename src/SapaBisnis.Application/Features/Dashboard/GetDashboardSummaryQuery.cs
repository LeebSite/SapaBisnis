using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Dashboard;

/// <summary>
/// Ringkasan dashboard (Blueprint Bab 7, Tahap 7): angka hari ini dalam
/// batas hari WIB + 5 percakapan dan 5 order terbaru.
/// </summary>
public record GetDashboardSummaryQuery : IRequest<Result<DashboardSummaryDto>>;

public record DashboardSummaryDto(
    int MessagesToday,
    int OpenConversations,
    int OrdersToday,
    decimal RevenueToday,
    int BookingsToday,
    IReadOnlyList<RecentConversationDto> RecentConversations,
    IReadOnlyList<RecentOrderDto> RecentOrders);

public record RecentConversationDto(
    Guid ConversationId,
    string ContactName,
    string ContactPhone,
    string Status,
    string? LastMessage,
    DateTimeOffset? LastMessageAt);

public record RecentOrderDto(
    Guid OrderId,
    string ContactName,
    decimal Total,
    string Status,
    DateTimeOffset CreatedAt);

public class GetDashboardSummaryQueryHandler : IRequestHandler<GetDashboardSummaryQuery, Result<DashboardSummaryDto>>
{
    private readonly IAppDbContext _db;
    private readonly IDateTimeService _clock;

    public GetDashboardSummaryQueryHandler(IAppDbContext db, IDateTimeService clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<Result<DashboardSummaryDto>> Handle(GetDashboardSummaryQuery request, CancellationToken ct)
    {
        // Batas hari ini dalam WIB (UTC+7): 00.00–24.00 WIB.
        var nowWib = _clock.UtcNow.AddHours(7);
        var startWib = new DateTimeOffset(nowWib.Year, nowWib.Month, nowWib.Day, 0, 0, 0, TimeSpan.FromHours(7));
        var endWib = startWib.AddDays(1);

        var messagesToday = await _db.Messages
            .CountAsync(m => m.CreatedAt >= startWib && m.CreatedAt < endWib, ct);

        var openConversations = await _db.Conversations
            .CountAsync(c => c.Status == ConversationStatus.Open, ct);

        var ordersToday = await _db.Orders
            .CountAsync(o => o.CreatedAt >= startWib && o.CreatedAt < endWib, ct);

        // Pemasukan hari ini = pembayaran yang lunas (settlement/capture)
        // menurut waktu notifikasi Midtrans diterima (CreatedAt).
        var revenueToday = await _db.Payments
            .Where(p => (p.Status == PaymentStatuses.Settlement || p.Status == PaymentStatuses.Capture)
                && p.CreatedAt >= startWib && p.CreatedAt < endWib)
            .SumAsync(p => (decimal?)p.GrossAmount, ct) ?? 0m;

        // Booking hari ini = slot yang dijadwalkan hari ini (StartAt),
        // bukan booking yang dibuat hari ini.
        var bookingsToday = await _db.Bookings
            .CountAsync(b => b.StartAt >= startWib && b.StartAt < endWib
                && b.Status != BookingStatus.Cancelled, ct);

        var recentConversations = await _db.Conversations
            .OrderByDescending(c => c.LastMessageAt ?? c.CreatedAt)
            .Take(5)
            .Select(c => new RecentConversationDto(
                c.Id,
                c.Contact.Name ?? c.Contact.PhoneNumber,
                c.Contact.PhoneNumber,
                c.Status.ToString(),
                _db.Messages
                    .Where(m => m.ConversationId == c.Id)
                    .OrderByDescending(m => m.CreatedAt)
                    .Select(m => m.Body)
                    .FirstOrDefault(),
                c.LastMessageAt))
            .ToListAsync(ct);

        var recentOrders = await _db.Orders
            .OrderByDescending(o => o.CreatedAt)
            .Take(5)
            .Select(o => new RecentOrderDto(
                o.Id,
                o.Contact.Name ?? o.Contact.PhoneNumber,
                o.Total,
                o.Status.ToString(),
                o.CreatedAt))
            .ToListAsync(ct);

        return Result<DashboardSummaryDto>.Success(new DashboardSummaryDto(
            messagesToday,
            openConversations,
            ordersToday,
            revenueToday,
            bookingsToday,
            recentConversations,
            recentOrders));
    }
}
