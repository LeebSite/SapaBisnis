namespace SapaBisnis.Application.Features.Auth;

public record AuthResponse(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessTokenExpiresAt,
    Guid UserId,
    string FullName,
    string Email,
    IReadOnlyList<string> Roles);
