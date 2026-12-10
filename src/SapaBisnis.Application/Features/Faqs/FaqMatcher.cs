using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Application.Features.Faqs;

/// <summary>
/// Pencocokan FAQ berbasis kata kunci (murni, tanpa database) — dipakai
/// AI agent rule-based Tahap 6 dan unit test. Aturan: pesan dipecah jadi
/// kata isi (huruf kecil, minimal 3 huruf, tanpa stopword Bahasa Indonesia);
/// skor FAQ = jumlah kata isi pesan yang muncul di pertanyaan + keywords FAQ,
/// ditambah 2 bila ada frasa keyword yang muncul utuh di pesan. FAQ dengan
/// skor tertinggi menang bila skornya minimal 2 — di bawah itu AI tidak
/// boleh menjawab dari FAQ (harus handoff), supaya AI tidak mengarang
/// jawaban dari satu kata yang kebetulan sama.
/// </summary>
public static class FaqMatcher
{
    private static readonly string[] Stopwords =
    [
        "yang", "dan", "atau", "di", "ke", "dari", "untuk", "dengan", "apa",
        "apakah", "bagaimana", "berapa", "kapan", "dimana", "saya", "aku",
        "kak", "min", "mau", "tanya", "tolong", "dong", "ya", "nya", "kah",
        "ini", "itu", "ada", "nggak", "tidak", "bisa", "boleh", "mas",
        "mbak", "bang", "gan", "sis", "the", "pak", "bu"
    ];

    /// <summary>Cari FAQ yang paling cocok untuk pesan pelanggan, atau null bila tidak ada yang cukup cocok.</summary>
    public static FaqDocument? CariJawaban(string pesan, IEnumerable<FaqDocument> faqs)
    {
        if (string.IsNullOrWhiteSpace(pesan))
        {
            return null;
        }

        var pesanNormal = Normalisasi(pesan);
        var kataPesan = KataIsi(pesanNormal).Distinct().ToList();
        if (kataPesan.Count == 0)
        {
            return null;
        }

        FaqDocument? terbaik = null;
        var skorTerbaik = 0;

        foreach (var faq in faqs.Where(f => f.IsActive))
        {
            var kataFaq = KataIsi(Normalisasi(faq.Question))
                .Concat(KataKunci(faq.Keywords).SelectMany(k => KataIsi(Normalisasi(k))))
                .Distinct()
                .ToHashSet();
            var skor = kataPesan.Count(k => kataFaq.Contains(k));

            // Frasa keyword utuh ("jam buka") lebih kuat dari satu kata.
            foreach (var frasa in KataKunci(faq.Keywords))
            {
                var frasaNormal = Normalisasi(frasa);
                if (frasaNormal.Length >= 3 && pesanNormal.Contains(frasaNormal))
                {
                    skor += 2;
                }
            }

            if (skor > skorTerbaik)
            {
                skorTerbaik = skor;
                terbaik = faq;
            }
        }

        return skorTerbaik >= 2 ? terbaik : null;
    }

    private static string Normalisasi(string teks)
        => new string(teks.ToLowerInvariant()
            .Select(c => char.IsLetterOrDigit(c) || c == ' ' ? c : ' ')
            .ToArray());

    private static IEnumerable<string> KataIsi(string teksNormal)
        => teksNormal.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(k => k.Length >= 3 && !Stopwords.Contains(k));

    private static IEnumerable<string> KataKunci(string? keywords)
        => string.IsNullOrWhiteSpace(keywords)
            ? []
            : keywords.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(k => k.Trim());
}
