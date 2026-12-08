using SapaBisnis.Domain.Identity;

namespace SapaBisnis.Application.Common.Interfaces;

public interface ITokenService
{
    string GenerateAccessToken(AppUser user, IEnumerable<string> roles, IEnumerable<string> permissions);

    // Mengembalikan pasangan: entity yang disimpan (token sudah di-hash)
    // dan token plaintext yang hanya diberikan sekali ke client.
    // Plaintext tidak pernah disimpan di database.
    (RefreshToken Stored, string PlainToken) GenerateRefreshToken(Guid userId);

    // Hash SHA256 (hex, huruf kecil) untuk lookup refresh token.
    // Deterministik: token yang sama selalu menghasilkan hash yang sama.
    string ComputeRefreshTokenHash(string plainToken);
}
