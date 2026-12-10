using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Features.Faqs;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Infrastructure.Ai;

/// <summary>
/// Tool toko untuk Semantic Kernel (Blueprint Bab 6, Tahap 6): method C#
/// yang bisa dipanggil model sebagai tool. Semua tool membaca sumber yang
/// sama dengan provider rule-based — FAQ, katalog, slot — supaya jawaban
/// model tetap berpijak pada data toko, bukan karangan.
/// </summary>
public sealed class TokoPlugin
{
    private readonly IServiceScopeFactory _scopes;

    public TokoPlugin(IServiceScopeFactory scopes)
    {
        _scopes = scopes;
    }

    [KernelFunction]
    [Description("Cari jawaban FAQ toko untuk pertanyaan pelanggan. Kembalikan jawaban apa adanya bila cocok.")]
    public async Task<string> CariFaq(
        [Description("Pertanyaan pelanggan, apa adanya")] string pertanyaan)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var faqs = await db.FaqDocuments.Where(f => f.IsActive).ToListAsync();
        var cocok = FaqMatcher.CariJawaban(pertanyaan, faqs);
        return cocok is null ? "Tidak ada FAQ yang cocok." : cocok.Answer;
    }

    [KernelFunction]
    [Description("Cari item katalog yang tersedia beserta harganya. Isi kata kunci dengan nama produk bila pelanggan menyebutnya, atau kosongkan untuk daftar singkat.")]
    public async Task<string> CariKatalog(
        [Description("Nama produk atau kata kunci, boleh kosong")] string kataKunci)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var items = await db.CatalogItems
            .Where(i => i.IsAvailable)
            .OrderBy(i => i.Name)
            .Take(10)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(kataKunci))
        {
            var kunci = kataKunci.Trim().ToLowerInvariant();
            items = items.Where(i => i.Name.ToLowerInvariant().Contains(kunci)).ToList();
        }

        if (items.Count == 0)
        {
            return "Tidak ada item katalog yang cocok.";
        }

        return string.Join("\n", items.Select(i =>
            $"- {i.Name}: Rp{i.Price:N0}"
            + (string.IsNullOrWhiteSpace(i.Description) ? "" : $" — {i.Description.Trim()}")));
    }

    [KernelFunction]
    [Description("Cek slot booking yang terisi pada satu tanggal. Kembalikan jam-jam yang sudah terisi per resource.")]
    public async Task<string> CekSlot(
        [Description("Tanggal yang dicek, format yyyy-MM-dd")] string tanggal)
    {
        if (!DateOnly.TryParseExact(
                tanggal.Trim(), "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var hari))
        {
            return "Format tanggal tidak valid. Pakai yyyy-MM-dd, mis. 2026-12-15.";
        }

        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var offsetWib = TimeSpan.FromHours(7);
        var awalUtc = new DateTimeOffset(hari.ToDateTime(TimeOnly.MinValue).Add(-offsetWib), TimeSpan.Zero);
        var akhirUtc = awalUtc.AddDays(1);

        var bookings = await db.Bookings
            .Where(b => b.Status != BookingStatus.Cancelled
                && b.StartAt < akhirUtc && b.EndAt > awalUtc)
            .OrderBy(b => b.StartAt)
            .ToListAsync();

        if (bookings.Count == 0)
        {
            return $"Tidak ada booking pada {hari:dd/MM/yyyy}. Semua slot 09.00–21.00 WIB kosong.";
        }

        var jamBuka = awalUtc.AddHours(9);
        var jamTutup = awalUtc.AddHours(21);
        var perResource = bookings
            .GroupBy(b => b.Resource)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var sibuk = g.Select(b => (
                        Mulai: b.StartAt < jamBuka ? jamBuka : b.StartAt,
                        Selesai: b.EndAt > jamTutup ? jamTutup : b.EndAt))
                    .Where(r => r.Selesai > r.Mulai)
                    .OrderBy(r => r.Mulai)
                    .Select(r => $"{r.Mulai.ToOffset(offsetWib):HH.mm}–{r.Selesai.ToOffset(offsetWib):HH.mm}");
                return $"- {g.Key}: terisi {string.Join(", ", sibuk)} (jam kerja 09.00–21.00 WIB)";
            });
        return string.Join("\n", perResource);
    }
}
