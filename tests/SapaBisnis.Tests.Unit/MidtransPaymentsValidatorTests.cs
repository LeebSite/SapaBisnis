using FluentAssertions;
using SapaBisnis.Application.Features.Payments;

namespace SapaBisnis.Tests.Unit;

/// <summary>
/// Test validator Pembayaran QRIS Tahap 5 — tanpa database.
/// Aturan batas (order wajib, field notifikasi wajib) dicek di sini;
/// alur settlement dan signature dicek di integration test.
/// </summary>
public class MidtransPaymentsValidatorTests
{
    [Fact]
    public void CreateQrisPayment_OrderKosong_ShouldInvalid()
    {
        var result = new CreateQrisPaymentCommandValidator()
            .Validate(new CreateQrisPaymentCommand(Guid.Empty));

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void CreateQrisPayment_Valid_ShouldValid()
    {
        var result = new CreateQrisPaymentCommandValidator()
            .Validate(new CreateQrisPaymentCommand(Guid.NewGuid()));

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void ProcessNotification_TanpaOrderId_ShouldInvalid()
    {
        var result = new ProcessMidtransNotificationCommandValidator()
            .Validate(new ProcessMidtransNotificationCommand(
                string.Empty, null, "settlement", "200", "20000.00", "abc"));

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void ProcessNotification_Valid_ShouldValid()
    {
        var result = new ProcessMidtransNotificationCommandValidator()
            .Validate(new ProcessMidtransNotificationCommand(
                "SB-abc12345-20260101000000", "tx-1", "settlement", "200", "20000.00", "abc"));

        result.IsValid.Should().BeTrue();
    }
}
