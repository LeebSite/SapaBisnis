using FluentAssertions;
using SapaBisnis.Application.Features.Products;

namespace SapaBisnis.Tests.Unit;

public class CreateProductValidatorTests
{
    private readonly CreateProductCommandValidator _validator = new();

    [Fact]
    public void ValidCommand_ShouldPass()
    {
        var result = _validator.Validate(new CreateProductCommand("Kopi", "Kopi susu", 15000, 10, true));

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void EmptyName_ShouldFail()
    {
        var result = _validator.Validate(new CreateProductCommand("", null, 15000, 10, true));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Name");
    }

    [Fact]
    public void NegativePrice_ShouldFail()
    {
        var result = _validator.Validate(new CreateProductCommand("Kopi", null, -100, 10, true));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Price");
    }

    [Fact]
    public void NegativeStock_ShouldFail()
    {
        var result = _validator.Validate(new CreateProductCommand("Kopi", null, 15000, -1, true));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Stock");
    }
}
