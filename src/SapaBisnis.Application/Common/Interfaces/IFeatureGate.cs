namespace SapaBisnis.Application.Common.Interfaces;

/// <summary>
/// Titik ekstensi untuk fitur Pro (Blueprint Bab 3).
/// Di v1 Core, implementasinya selalu mengembalikan Core aktif:
/// tidak ada paywall, tidak ada fitur v1 yang dikunci.
/// Fitur Pro nanti dicek lewat implementasi lain + license key,
/// tanpa mengubah use case yang sudah ada.
/// </summary>
public interface IFeatureGate
{
    /// <summary>True bila fitur bernama <paramref name="feature"/> aktif untuk instalasi ini.</summary>
    bool IsEnabled(string feature);
}
