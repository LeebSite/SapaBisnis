using FluentAssertions;
using SapaBisnis.Application.Features.Templates;

namespace SapaBisnis.Tests.Unit;

public class TemplateRendererTests
{
    [Fact]
    public void Render_PlaceholderNamaDanNomor_ShouldDiganti()
    {
        TemplateRenderer.Render("Halo {{nama}}, nomor kamu {{nomor}}.", "Budi", "6281234567890")
            .Should().Be("Halo Budi, nomor kamu 6281234567890.");
    }

    [Fact]
    public void Render_NamaKosong_ShouldPakaiPelanggan()
    {
        TemplateRenderer.Render("Halo {{nama}}!", null, "6281234567890")
            .Should().Be("Halo Pelanggan!");
    }

    [Fact]
    public void Render_PlaceholderBedaHurufBesar_ShouldTetapDiganti()
    {
        TemplateRenderer.Render("Halo {{NAMA}}!", "Sari", "6281234567890")
            .Should().Be("Halo Sari!");
    }

    [Fact]
    public void Render_PlaceholderTidakDikenal_ShouldDibiarkan()
    {
        TemplateRenderer.Render("Kode {{kode}} berlaku hari ini.", "Budi", "6281234567890")
            .Should().Be("Kode {{kode}} berlaku hari ini.");
    }

    [Fact]
    public void Render_TanpaPlaceholder_ShouldTidakBerubah()
    {
        TemplateRenderer.Render("Promo akhir pekan!", "Budi", "6281234567890")
            .Should().Be("Promo akhir pekan!");
    }
}
