using FluentAssertions;
using SapaBisnis.Application.Features.Inbox;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Tests.Unit;

/// <summary>
/// Test validator inbox Tahap 2 — tanpa database.
/// Aturan batas (4000 karakter balasan, 50 karakter label,
/// 2000 karakter catatan) dicek di sini, bukan di integration test.
/// </summary>
public class InboxValidatorTests
{
    [Fact]
    public void Reply_BodyKosong_ShouldInvalid()
    {
        var result = new ReplyToConversationCommandValidator()
            .Validate(new ReplyToConversationCommand(Guid.NewGuid(), "   "));

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Reply_Body4001Karakter_ShouldInvalid()
    {
        var result = new ReplyToConversationCommandValidator()
            .Validate(new ReplyToConversationCommand(Guid.NewGuid(), new string('a', 4001)));

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Reply_BodyValid_ShouldValid()
    {
        var result = new ReplyToConversationCommandValidator()
            .Validate(new ReplyToConversationCommand(Guid.NewGuid(), "Halo, ada yang bisa dibantu?"));

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Label_KosongAtau51Karakter_ShouldInvalid()
    {
        var validator = new AddConversationLabelCommandValidator();

        validator.Validate(new AddConversationLabelCommand(Guid.NewGuid(), " ")).IsValid.Should().BeFalse();
        validator.Validate(new AddConversationLabelCommand(Guid.NewGuid(), new string('a', 51))).IsValid.Should().BeFalse();
        validator.Validate(new AddConversationLabelCommand(Guid.NewGuid(), "vip")).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Note_KosongAtau2001Karakter_ShouldInvalid()
    {
        var validator = new AddConversationNoteCommandValidator();

        validator.Validate(new AddConversationNoteCommand(Guid.NewGuid(), "")).IsValid.Should().BeFalse();
        validator.Validate(new AddConversationNoteCommand(Guid.NewGuid(), new string('a', 2001))).IsValid.Should().BeFalse();
        validator.Validate(new AddConversationNoteCommand(Guid.NewGuid(), "Follow-up besok pagi.")).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Status_NilaiEnumTidakDikenal_ShouldInvalid()
    {
        var result = new ChangeConversationStatusCommandValidator()
            .Validate(new ChangeConversationStatusCommand(Guid.NewGuid(), (ConversationStatus)99));

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Status_Resolved_ShouldValid()
    {
        var result = new ChangeConversationStatusCommandValidator()
            .Validate(new ChangeConversationStatusCommand(Guid.NewGuid(), ConversationStatus.Resolved));

        result.IsValid.Should().BeTrue();
    }
}
