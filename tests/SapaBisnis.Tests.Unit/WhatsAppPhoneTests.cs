using FluentAssertions;
using SapaBisnis.Application.Common.WhatsApp;

namespace SapaBisnis.Tests.Unit;

public class WhatsAppPhoneTests
{
    [Theory]
    [InlineData("+62 812-3456-7890", "6281234567890")]
    [InlineData("6281234567890@s.whatsapp.net", "6281234567890")]
    [InlineData("081234567890", "6281234567890")]
    [InlineData("6281234567890", "6281234567890")]
    [InlineData("  +1 (555) 123-4567 ", "15551234567")]
    public void Normalize_FormatBermacam_ShouldHasilkanDigitSaja(string raw, string expected)
    {
        WhatsAppPhone.Normalize(raw).Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Normalize_Kosong_ShouldHasilkanStringKosong(string? raw)
    {
        WhatsAppPhone.Normalize(raw).Should().Be(string.Empty);
    }
}
