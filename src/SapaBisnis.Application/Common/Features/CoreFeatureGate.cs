using SapaBisnis.Application.Common.Interfaces;

namespace SapaBisnis.Application.Common.Features;

/// <summary>Implementasi v1 Core: semua fitur Core aktif, fitur Pro nonaktif.</summary>
public sealed class CoreFeatureGate : IFeatureGate
{
    public bool IsEnabled(string feature) => feature.StartsWith("core.", StringComparison.OrdinalIgnoreCase);
}
