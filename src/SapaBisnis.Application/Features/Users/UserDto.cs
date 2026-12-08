using SapaBisnis.Domain.Identity;

namespace SapaBisnis.Application.Features.Users;

public record UserDto(Guid Id, string FullName, string Email, IReadOnlyList<string> Roles)
{
    public static UserDto From(AppUser u, IReadOnlyList<string> roles) =>
        new(u.Id, u.FullName, u.Email ?? string.Empty, roles);
}
