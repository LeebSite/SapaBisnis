using FluentAssertions;
using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Tests.Unit;

public class ResultTests
{
    [Fact]
    public void Success_ShouldHaveValue_AndNoError()
    {
        var result = Result<int>.Success(42);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(42);
        result.Error.Should().BeNull();
    }

    [Fact]
    public void Failure_ShouldHaveError_AndNoValue()
    {
        var error = Error.NotFound("Produk tidak ditemukan.");
        var result = Result<int>.Failure(error);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Be(error);
        result.Error!.StatusCode.Should().Be(404);
    }

    [Fact]
    public void NonGenericSuccess_ShouldBeSuccess()
    {
        var result = Result.Success();

        result.IsSuccess.Should().BeTrue();
        result.Error.Should().BeNull();
    }
}
