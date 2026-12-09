using FluentAssertions;
using SapaBisnis.Application.Features.Contacts;
using SapaBisnis.Application.Features.Pipeline;

namespace SapaBisnis.Tests.Unit;

/// <summary>
/// Test validator Kontak &amp; Pipeline Tahap 3 — tanpa database.
/// Aturan batas (nomor wajib diisi, nama tahap maksimal 50 karakter,
/// posisi pindah tidak boleh negatif, reorder wajib berisi daftar
/// tahap) dicek di sini, bukan di integration test.
/// </summary>
public class ContactsPipelineValidatorTests
{
    [Fact]
    public void CreateContact_NomorKosong_ShouldInvalid()
    {
        var result = new CreateContactCommandValidator()
            .Validate(new CreateContactCommand("   ", "Sari", "manual", true, null));

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void CreateContact_Nomor31Karakter_ShouldInvalid()
    {
        var result = new CreateContactCommandValidator()
            .Validate(new CreateContactCommand(new string('1', 31), null, null, false, null));

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void CreateContact_Valid_ShouldValid()
    {
        var result = new CreateContactCommandValidator()
            .Validate(new CreateContactCommand("+62 812-3456-7890", "Sari", "manual", true, ["vip"]));

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void CreatePipelineStage_Nama51Karakter_ShouldInvalid()
    {
        var result = new CreatePipelineStageCommandValidator()
            .Validate(new CreatePipelineStageCommand(new string('a', 51), null));

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void MoveDeal_PosisiNegatif_ShouldInvalid()
    {
        var result = new MoveDealCommandValidator()
            .Validate(new MoveDealCommand(Guid.NewGuid(), Guid.NewGuid(), -1));

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void MoveDeal_TanpaPosisi_ShouldValid()
    {
        var result = new MoveDealCommandValidator()
            .Validate(new MoveDealCommand(Guid.NewGuid(), Guid.NewGuid(), null));

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Reorder_DaftarKosong_ShouldInvalid()
    {
        var result = new ReorderPipelineStagesCommandValidator()
            .Validate(new ReorderPipelineStagesCommand([]));

        result.IsValid.Should().BeFalse();
    }
}
