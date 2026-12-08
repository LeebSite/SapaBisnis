namespace SapaBisnis.Application.Common.WhatsApp;

/// <summary>
/// Normalisasi nomor WhatsApp ke format digit saja, tanpa "+".
/// Meta Cloud API dan Evolution API sama-sama memakai format ini.
/// </summary>
public static class WhatsAppPhone
{
    /// <summary>
    /// " +62 812-3456-7890 " → "6281234567890".
    /// "6281234567890@s.whatsapp.net" (remoteJid Evolution) → "6281234567890".
    /// Nomor lokal "0812..." diubah ke "62812..." (kode negara Indonesia).
    /// Mengembalikan string kosong bila tidak ada digit sama sekali.
    /// </summary>
    public static string Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var at = raw.IndexOf('@');
        var number = at >= 0 ? raw[..at] : raw;
        var digits = new string(number.Where(char.IsDigit).ToArray());

        if (digits.StartsWith("0", StringComparison.Ordinal))
        {
            digits = "62" + digits[1..];
        }

        return digits;
    }
}
