namespace SapaBisnis.Application.Common.Options;

/// <summary>
/// Konfigurasi AI agent (Blueprint Bab 6, Tahap 6), dibaca dari section
/// "Ai" di appsettings atau environment (AI__*). Provider "rule" adalah
/// bawaan: agent berbasis aturan (FAQ + katalog + slot) tanpa kunci API
/// dan tanpa biaya. Provider "openai" memakai Semantic Kernel +
/// Microsoft.Extensions.AI ke model OpenAI — butuh AI_API_KEY.
/// </summary>
public class AiOptions
{
    /// <summary>
    /// Saklar darurat AI: false = AI tidak membalas sama sekali (semua
    /// percakapan ditangani manusia). Default true.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Provider AI: "rule" (bawaan) atau "openai".</summary>
    public string Provider { get; set; } = "rule";

    /// <summary>Kunci API provider (AI_API_KEY). Kosong bila provider "rule".</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Model yang dipakai provider "openai", mis. "gpt-4o-mini".</summary>
    public string Model { get; set; } = "gpt-4o-mini";

    /// <summary>Endpoint kustom (OpenAI-compatible). Kosong = api.openai.com.</summary>
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>Panjang maksimal balasan AI dalam karakter.</summary>
    public int MaxReplyLength { get; set; } = 1000;

    /// <summary>Nama usaha, dipakai sapaan AI. Kosong = "kami".</summary>
    public string BusinessName { get; set; } = string.Empty;

    /// <summary>Info usaha singkat (jam buka, lokasi) untuk konteks AI.</summary>
    public string BusinessInfo { get; set; } = string.Empty;
}
