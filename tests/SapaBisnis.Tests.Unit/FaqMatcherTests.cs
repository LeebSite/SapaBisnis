using FluentAssertions;
using SapaBisnis.Application.Features.Faqs;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Tests.Unit;

public class FaqMatcherTests
{
    private static FaqDocument Faq(string question, string answer, string? keywords = null, bool aktif = true)
        => new() { Question = question, Answer = answer, Keywords = keywords, IsActive = aktif };

    [Fact]
    public void CariJawaban_PertanyaanSama_ShouldKetemu()
    {
        var faqs = new[]
        {
            Faq("Jam berapa toko buka?", "Kami buka 09.00–21.00.", "jam buka, operasional"),
            Faq("Bagaimana cara memesan?", "Balas chat ini dengan nama produk.", "cara order")
        };

        var hasil = FaqMatcher.CariJawaban("Jam berapa toko buka?", faqs);

        hasil.Should().NotBeNull();
        hasil!.Answer.Should().Be("Kami buka 09.00–21.00.");
    }

    [Fact]
    public void CariJawaban_FrasaKeyword_ShouldKetemu()
    {
        var faqs = new[]
        {
            Faq("Jam berapa toko buka?", "Kami buka 09.00–21.00.", "jam buka, operasional")
        };

        var hasil = FaqMatcher.CariJawaban("Toko buka jam berapa ya?", faqs);

        hasil.Should().NotBeNull();
        hasil!.Answer.Should().Be("Kami buka 09.00–21.00.");
    }

    [Fact]
    public void CariJawaban_SatuKataSaja_ShouldNull()
    {
        // Satu kata yang kebetulan sama tidak boleh memicu jawaban —
        // AI harus handoff daripada mengarang.
        var faqs = new[]
        {
            Faq("Jam berapa toko buka?", "Kami buka 09.00–21.00.", "jam buka, operasional")
        };

        FaqMatcher.CariJawaban("Toko", faqs).Should().BeNull();
    }

    [Fact]
    public void CariJawaban_TidakAdaYangCocok_ShouldNull()
    {
        var faqs = new[]
        {
            Faq("Jam berapa toko buka?", "Kami buka 09.00–21.00.", "jam buka, operasional")
        };

        FaqMatcher.CariJawaban("Apakah ada diskon member?", faqs).Should().BeNull();
    }

    [Fact]
    public void CariJawaban_FaqNonaktif_ShouldDiabaikan()
    {
        var faqs = new[]
        {
            Faq("Jam berapa toko buka?", "Kami buka 09.00–21.00.", "jam buka", aktif: false)
        };

        FaqMatcher.CariJawaban("Jam berapa toko buka?", faqs).Should().BeNull();
    }

    [Fact]
    public void CariJawaban_PesanKosong_ShouldNull()
    {
        var faqs = new[] { Faq("Jam berapa toko buka?", "Kami buka 09.00–21.00.") };

        FaqMatcher.CariJawaban("   ", faqs).Should().BeNull();
    }
}
