using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Options;
using SapaBisnis.Application.Features.Faqs;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Infrastructure.Ai;

/// <summary>
/// AI agent berbasis aturan (Blueprint Bab 6, Tahap 6) — provider "rule"
/// bawaan, tanpa kunci API dan tanpa biaya. Menjawab dari tiga sumber saja:
/// FAQ toko, katalog, dan slot booking. Di luar ketiganya (atau bila
/// pelanggan minta manusia) AI handoff. Deterministik: jawaban FAQ dikirim
/// apa adanya, jawaban katalog/slot dihitung dari database — AI tidak
/// pernah mengarang harga atau jam.
/// </summary>
public class RuleBasedAiAgentService : IAiAgentService
{
    private static readonly string[] KataManusia =
        ["admin", "manusia", "customer service", "operator", "sambungkan", "orang asli"];

    private static readonly string[] KataSapaan =
        ["halo", "hai", "hi", "selamat pagi", "selamat siang", "selamat sore",
         "selamat malam", "assalamualaikum", "permisi", "pagi", "siang", "sore", "malam"];

    private static readonly string[] KataKatalog =
        ["katalog", "harga", "menu", "produk", "jasa", "daftar harga", "pricelist",
         "berapa harganya", "harganya berapa", "jual apa"];

    private static readonly string[] KataSlot =
        ["slot", "booking", "jadwal", "kosong", "reservasi", "book", "cek slot"];

    private static readonly TimeSpan OffsetWib = TimeSpan.FromHours(7);

    private readonly IServiceScopeFactory _scopes;
    private readonly AiOptions _options;
    private readonly ILogger<RuleBasedAiAgentService> _logger;

    public RuleBasedAiAgentService(
        IServiceScopeFactory scopes,
        IOptions<AiOptions> options,
        ILogger<RuleBasedAiAgentService> logger)
    {
        _scopes = scopes;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<AiReply> BalasAsync(
        Guid conversationId, string pesanPelanggan, CancellationToken cancellationToken = default)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();

        var pesan = pesanPelanggan.Trim();
        var normal = pesan.ToLowerInvariant();

        // 1. Minta manusia → handoff dulu, sebelum niat lain dibaca.
        if (KataManusia.Any(k => normal.Contains(k)))
        {
            return new AiReply(null, true, "Pelanggan meminta bicara dengan manusia.");
        }

        // 2. Terima kasih → balas sopan, tanpa handoff.
        if (normal.Contains("terima kasih") || normal.Contains("makasih"))
        {
            return new AiReply("Sama-sama! Ada lagi yang bisa saya bantu?", false, null);
        }

        var conversation = await db.Conversations
            .Include(c => c.Contact)
            .FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
        var namaUsaha = string.IsNullOrWhiteSpace(_options.BusinessName) ? "kami" : _options.BusinessName.Trim();

        // 3. Sapaan singkat → sambutan + tawarkan bantuan.
        if (AdalahSapaanSingkat(normal))
        {
            var sapaan = $"Halo{(string.IsNullOrWhiteSpace(conversation?.Contact.Name) ? "" : " " + conversation.Contact.Name.Trim())}! " +
                $"Selamat datang di {namaUsaha}. Saya asisten otomatis — saya bisa bantu jawab pertanyaan umum, " +
                "info katalog dan harga, serta cek slot booking. Untuk hal lain, ketik 'admin' dan admin kami akan membantu.";
            return new AiReply(sapaan, false, null);
        }

        // 4. FAQ toko.
        var faqs = await db.FaqDocuments.Where(f => f.IsActive).ToListAsync(cancellationToken);
        var faq = FaqMatcher.CariJawaban(pesan, faqs);
        if (faq is not null)
        {
            return new AiReply(faq.Answer, false, null);
        }

        // 5. Katalog & harga.
        if (KataKatalog.Any(k => normal.Contains(k)) || await MenyebutItemKatalogAsync(db, normal, cancellationToken))
        {
            return new AiReply(await JawabKatalogAsync(db, normal, cancellationToken), false, null);
        }

        // 6. Slot booking.
        if (KataSlot.Any(k => normal.Contains(k)))
        {
            return new AiReply(await JawabSlotAsync(db, normal, cancellationToken), false, null);
        }

        // 7. Di luar cakupan → handoff, jangan mengarang jawaban.
        _logger.LogInformation("AI rule-based handoff percakapan {ConversationId}: di luar cakupan.", conversationId);
        return new AiReply(null, true, "Pesan di luar cakupan FAQ, katalog, dan slot booking.");
    }

    private static bool AdalahSapaanSingkat(string normal)
    {
        var kata = normal.Split([' ', ',', '!', '.'], StringSplitOptions.RemoveEmptyEntries);
        return kata.Length <= 3 && kata.Any(k => KataSapaan.Contains(k));
    }

    private static async Task<bool> MenyebutItemKatalogAsync(IAppDbContext db, string normal, CancellationToken ct)
    {
        var namaItem = await db.CatalogItems.Select(i => i.Name).ToListAsync(ct);
        return namaItem.Any(n => !string.IsNullOrWhiteSpace(n) && normal.Contains(n.ToLowerInvariant()));
    }

    private async Task<string> JawabKatalogAsync(IAppDbContext db, string normal, CancellationToken ct)
    {
        var items = await db.CatalogItems.OrderBy(i => i.Name).Take(50).ToListAsync(ct);
        var cocok = items.FirstOrDefault(i => normal.Contains(i.Name.ToLowerInvariant()));
        if (cocok is not null)
        {
            if (!cocok.IsAvailable)
            {
                return $"Maaf, {cocok.Name} sedang habis. Silakan pilih item lain atau ketik 'admin' untuk dibantu.";
            }

            var detail = $"{cocok.Name} — Rp{cocok.Price:N0}";
            if (!string.IsNullOrWhiteSpace(cocok.Description))
            {
                detail += $"\n{cocok.Description.Trim()}";
            }

            return detail + "\n\nUntuk memesan, balas dengan nama item dan jumlahnya, atau ketik 'admin'.";
        }

        var tersedia = items.Where(i => i.IsAvailable).Take(5).ToList();
        if (tersedia.Count == 0)
        {
            return "Maaf, katalog kami sedang kosong. Ketik 'admin' dan admin kami akan membantu.";
        }

        var daftar = string.Join("\n", tersedia.Select(i => $"- {i.Name} — Rp{i.Price:N0}"));
        return $"Berikut katalog kami:\n{daftar}\n\nBalas nama produknya untuk detail, atau ketik 'admin' untuk dibantu.";
    }

    private async Task<string> JawabSlotAsync(IAppDbContext db, string normal, CancellationToken ct)
    {
        var tanggal = ParseTanggal(normal);
        if (tanggal is null)
        {
            return "Untuk tanggal berapa slotnya mau dicek? Contoh: besok, atau 15/12/2026.";
        }

        var awalHari = tanggal.Value.ToDateTime(TimeOnly.MinValue);
        var awalUtc = new DateTimeOffset(awalHari.Add(-OffsetWib), TimeSpan.Zero);
        var akhirUtc = awalUtc.AddDays(1);

        var bookings = await db.Bookings
            .Where(b => b.Status != BookingStatus.Cancelled
                && b.StartAt < akhirUtc && b.EndAt > awalUtc)
            .OrderBy(b => b.StartAt)
            .ToListAsync(ct);

        var labelTanggal = tanggal.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        if (bookings.Count == 0)
        {
            return $"Semua slot kosong pada {labelTanggal} (09.00–21.00 WIB). " +
                "Balas dengan jam yang diinginkan untuk booking, atau ketik 'admin'.";
        }

        var perResource = bookings
            .GroupBy(b => b.Resource)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var sibuk = SlotSibuk(g.ToList(), awalUtc);
                var kosong = SlotKosong(sibuk);
                var teksSibuk = string.Join(", ", sibuk.Select(r => $"{r.Mulai:HH.mm}–{r.Selesai:HH.mm}"));
                return $"- {g.Key} terisi {teksSibuk}; kosong {kosong}";
            });
        return $"Slot {labelTanggal} (09.00–21.00 WIB):\n{string.Join("\n", perResource)}\n\n" +
            "Balas dengan jam yang diinginkan untuk booking, atau ketik 'admin'.";
    }

    /// <summary>
    /// Rentang sibuk (jam WIB) dari booking yang tumpang tindih jam kerja
    /// 09.00–21.00. Rentang yang tumpang tindih digabung dulu.
    /// </summary>
    private static List<(TimeOnly Mulai, TimeOnly Selesai)> SlotSibuk(List<Booking> bookings, DateTimeOffset awalUtc)
    {
        var jamBuka = awalUtc.AddHours(9);
        var jamTutup = awalUtc.AddHours(21);
        var mentah = bookings
            .Select(b => (
                Mulai: b.StartAt < jamBuka ? jamBuka : b.StartAt,
                Selesai: b.EndAt > jamTutup ? jamTutup : b.EndAt))
            .Where(r => r.Selesai > r.Mulai)
            .OrderBy(r => r.Mulai)
            .Select(r => (
                Mulai: TimeOnly.FromDateTime(r.Mulai.ToOffset(OffsetWib).DateTime),
                Selesai: TimeOnly.FromDateTime(r.Selesai.ToOffset(OffsetWib).DateTime)))
            .ToList();

        var gabung = new List<(TimeOnly Mulai, TimeOnly Selesai)>();
        foreach (var rentang in mentah)
        {
            if (gabung.Count > 0 && rentang.Mulai <= gabung[^1].Selesai)
            {
                var terakhir = gabung[^1];
                gabung[^1] = (terakhir.Mulai, rentang.Selesai > terakhir.Selesai ? rentang.Selesai : terakhir.Selesai);
            }
            else
            {
                gabung.Add(rentang);
            }
        }

        return gabung;
    }

    /// <summary>Rentang kosong (jam WIB) dari daftar rentang sibuk yang sudah berurutan dan tergabung.</summary>
    private static string SlotKosong(List<(TimeOnly Mulai, TimeOnly Selesai)> sibuk)
    {
        var jamBuka = new TimeOnly(9, 0);
        var jamTutup = new TimeOnly(21, 0);
        var kosong = new List<string>();
        var cursor = jamBuka;
        foreach (var (mulai, selesai) in sibuk)
        {
            if (mulai > cursor)
            {
                kosong.Add($"{cursor:HH.mm}–{mulai:HH.mm}");
            }

            if (selesai > cursor)
            {
                cursor = selesai;
            }
        }

        if (cursor < jamTutup)
        {
            kosong.Add($"{cursor:HH.mm}–{jamTutup:HH.mm}");
        }

        return kosong.Count == 0 ? "tidak ada" : string.Join(", ", kosong);
    }

    /// <summary>
    /// Baca tanggal dari pesan: "hari ini", "besok", "lusa", atau dd/mm/yyyy
    /// (tahun boleh kosong = tahun berjalan). Semua tanggal dihitung dalam WIB.
    /// </summary>
    private static DateOnly? ParseTanggal(string normal)
    {
        var hariIniWib = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(OffsetWib).DateTime);
        if (normal.Contains("hari ini"))
        {
            return hariIniWib;
        }

        if (normal.Contains("besok"))
        {
            return hariIniWib.AddDays(1);
        }

        if (normal.Contains("lusa"))
        {
            return hariIniWib.AddDays(2);
        }

        var cocok = Regex.Match(normal, @"(\d{1,2})[/-](\d{1,2})(?:[/-](\d{2,4}))?");
        if (!cocok.Success)
        {
            return null;
        }

        var hari = int.Parse(cocok.Groups[1].Value, CultureInfo.InvariantCulture);
        var bulan = int.Parse(cocok.Groups[2].Value, CultureInfo.InvariantCulture);
        var tahun = cocok.Groups[3].Success
            ? int.Parse(cocok.Groups[3].Value, CultureInfo.InvariantCulture)
            : hariIniWib.Year;
        if (tahun < 100)
        {
            tahun += 2000;
        }

        try
        {
            return new DateOnly(tahun, bulan, hari);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}
