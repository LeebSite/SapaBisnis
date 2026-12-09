using FluentAssertions;
using SapaBisnis.Application.Features.Bookings;
using SapaBisnis.Application.Features.Catalog;
using SapaBisnis.Application.Features.Orders;

namespace SapaBisnis.Tests.Unit;

/// <summary>
/// Test validator Katalog, Order &amp; Booking Tahap 4 — tanpa database.
/// Aturan batas (nama item wajib, harga tidak negatif, order minimal
/// satu item dengan jumlah minimal 1, waktu selesai booking harus
/// setelah waktu mulai) dicek di sini, bukan di integration test.
/// </summary>
public class CatalogOrderBookingValidatorTests
{
    [Fact]
    public void CreateCatalogItem_HargaNegatif_ShouldInvalid()
    {
        var result = new CreateCatalogItemCommandValidator()
            .Validate(new CreateCatalogItemCommand("Kaos", null, null, -1000m));

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void CreateCatalogItem_Valid_ShouldValid()
    {
        var result = new CreateCatalogItemCommandValidator()
            .Validate(new CreateCatalogItemCommand("Kaos", "Katun", "Fashion", 50000m));

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void CreateOrder_TanpaItem_ShouldInvalid()
    {
        var result = new CreateOrderCommandValidator()
            .Validate(new CreateOrderCommand(Guid.NewGuid(), null, null, null, []));

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void CreateOrder_JumlahNol_ShouldInvalid()
    {
        var result = new CreateOrderCommandValidator()
            .Validate(new CreateOrderCommand(Guid.NewGuid(), null, null, null,
                [new OrderItemRequest(Guid.NewGuid(), 0)]));

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void CreateBooking_SelesaiSebelumMulai_ShouldInvalid()
    {
        var mulai = DateTimeOffset.UtcNow.AddDays(1);
        var result = new CreateBookingCommandValidator()
            .Validate(new CreateBookingCommand(
                Guid.NewGuid(), null, "Lapangan 1", mulai, mulai.AddHours(-1), null, null));

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void CreateBooking_Valid_ShouldValid()
    {
        var mulai = DateTimeOffset.UtcNow.AddDays(1);
        var result = new CreateBookingCommandValidator()
            .Validate(new CreateBookingCommand(
                Guid.NewGuid(), null, "Lapangan 1", mulai, mulai.AddHours(1), null, null));

        result.IsValid.Should().BeTrue();
    }
}
