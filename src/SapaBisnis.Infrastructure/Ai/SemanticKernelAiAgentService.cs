using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Options;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Infrastructure.Ai;

/// <summary>
/// AI agent berbasis Semantic Kernel + OpenAI (Blueprint Bab 6, Tahap 6)
/// — provider "openai", dipakai bila `Ai:Provider = openai` dan AI_API_KEY
/// diisi. Model hanya boleh menjawab dari tool toko (FAQ, katalog, slot);
/// prompt sistem memerintahkannya handoff — menjawab persis
/// "HANDOFF: &lt;alasan&gt;" — bila pertanyaan di luar ketiganya.
/// Bila provider gagal (kunci salah, jaringan putus), balasannya handoff,
/// bukan error ke pelanggan.
/// </summary>
public class SemanticKernelAiAgentService : IAiAgentService
{
    private const string PerintahSistem = """
        Kamu adalah asisten WhatsApp {0}. Jawab singkat, sopan, Bahasa Indonesia.
        Kamu HANYA boleh menjawab dari tool toko: CariFaq (FAQ toko), CariKatalog (produk & harga),
        dan CekSlot (slot booking). Jangan mengarang harga, jam, atau info usaha.
        Bila pertanyaan pelanggan di luar FAQ, katalog, dan slot booking — atau pelanggan minta
        manusia/admin — jawab persis dengan format ini, tanpa tambahan apa pun:
        HANDOFF: <alasan singkat>
        """;

    private readonly Kernel _kernel;
    private readonly IServiceScopeFactory _scopes;
    private readonly AiOptions _options;
    private readonly ILogger<SemanticKernelAiAgentService> _logger;

    public SemanticKernelAiAgentService(
        IServiceScopeFactory scopes,
        IOptions<AiOptions> options,
        ILogger<SemanticKernelAiAgentService> logger)
    {
        _scopes = scopes;
        _options = options.Value;
        _logger = logger;

        var builder = Kernel.CreateBuilder();
        if (!string.IsNullOrWhiteSpace(_options.Endpoint))
        {
            builder.AddOpenAIChatCompletion(
                _options.Model, new Uri(_options.Endpoint), _options.ApiKey);
        }
        else
        {
            builder.AddOpenAIChatCompletion(_options.Model, _options.ApiKey);
        }

        builder.Plugins.AddFromObject(new TokoPlugin(scopes), "Toko");
        _kernel = builder.Build();
    }

    public async Task<AiReply> BalasAsync(
        Guid conversationId, string pesanPelanggan, CancellationToken cancellationToken = default)
    {
        var namaUsaha = string.IsNullOrWhiteSpace(_options.BusinessName) ? "kami" : _options.BusinessName.Trim();
        var riwayat = await MuatRiwayatAsync(conversationId, cancellationToken);

        var prompt = string.Format(PerintahSistem, namaUsaha)
            + "\n\nRiwayat chat (10 pesan terakhir):\n" + riwayat
            + "\n\nPesan pelanggan: " + pesanPelanggan.Trim();

        try
        {
            var hasil = await _kernel.InvokePromptAsync(
                prompt,
                new KernelArguments(new PromptExecutionSettings
                {
                    FunctionChoiceBehavior = FunctionChoiceBehavior.Auto()
                }),
                cancellationToken: cancellationToken);
            var teks = hasil.GetValue<string>()?.Trim() ?? string.Empty;

            if (teks.StartsWith("HANDOFF:", StringComparison.OrdinalIgnoreCase))
            {
                return new AiReply(null, true, teks["HANDOFF:".Length..].Trim());
            }

            if (string.IsNullOrWhiteSpace(teks))
            {
                return new AiReply(null, true, "AI tidak menghasilkan jawaban.");
            }

            return new AiReply(teks, false, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AI provider openai gagal membalas percakapan {ConversationId}.", conversationId);
            return new AiReply(null, true, "AI gagal menjawab (provider error) — diserahkan ke manusia.");
        }
    }

    private async Task<string> MuatRiwayatAsync(Guid conversationId, CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var pesan = await db.Messages
            .Where(m => m.ConversationId == conversationId)
            .OrderByDescending(m => m.SentAt)
            .Take(10)
            .ToListAsync(ct);
        pesan.Reverse();
        if (pesan.Count == 0)
        {
            return "(belum ada riwayat)";
        }

        return string.Join("\n", pesan.Select(m =>
            $"{(m.Direction == MessageDirection.In ? "Pelanggan" : "Toko")}: {m.Body}"));
    }
}
