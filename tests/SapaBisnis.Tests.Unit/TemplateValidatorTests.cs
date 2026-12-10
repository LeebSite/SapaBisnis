using FluentAssertions;
using SapaBisnis.Application.Features.Templates;

namespace SapaBisnis.Tests.Unit;

public class TemplateValidatorTests
{
    private readonly CreateMessageTemplateCommandValidator _validator = new();

    [Fact]
    public void Validate_TemplateLengkap_ShouldValid()
    {
        var hasil = _validator.Validate(new CreateMessageTemplateCommand(
            "Promo Akhir Pekan", "marketing", "Halo {{nama}}, ada promo!", "id", null));

        hasil.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("promo")]
    public void Validate_KategoriBukanMarketingAtauUtility_ShouldTidakValid(string kategori)
    {
        var hasil = _validator.Validate(new CreateMessageTemplateCommand(
            "Promo", kategori, "Halo!", "id", null));

        hasil.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validate_IsiKosong_ShouldTidakValid()
    {
        var hasil = _validator.Validate(new CreateMessageTemplateCommand(
            "Promo", "marketing", "   ", "id", null));

        hasil.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validate_NamaTerlaluPanjang_ShouldTidakValid()
    {
        var hasil = _validator.Validate(new CreateMessageTemplateCommand(
            new string('A', 101), "utility", "Halo!", "id", null));

        hasil.IsValid.Should().BeFalse();
    }
}
