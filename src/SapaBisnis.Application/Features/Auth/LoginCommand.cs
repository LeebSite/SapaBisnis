using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Identity;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Common.Permissions;
using SapaBisnis.Domain.Identity;

namespace SapaBisnis.Application.Features.Auth;

public record LoginCommand(string Email, string Password) : IRequest<Result<AuthResponse>>;

public class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public class LoginCommandHandler : IRequestHandler<LoginCommand, Result<AuthResponse>>
{
    private readonly UserManager<AppUser> _users;
    private readonly ITokenService _tokens;
    private readonly IAppDbContext _db;
    private readonly IDateTimeService _clock;

    public LoginCommandHandler(UserManager<AppUser> users, ITokenService tokens, IAppDbContext db, IDateTimeService clock)
    {
        _users = users;
        _tokens = tokens;
        _db = db;
        _clock = clock;
    }

    public async Task<Result<AuthResponse>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var user = await _users.FindByEmailAsync(request.Email);
        if (user is null)
        {
            return Result<AuthResponse>.Failure(Error.Unauthorized("Email atau password salah."));
        }

        var valid = await _users.CheckPasswordAsync(user, request.Password);
        if (!valid)
        {
            return Result<AuthResponse>.Failure(Error.Unauthorized("Email atau password salah."));
        }

        var roles = await _users.GetRolesAsync(user);
        var permissions = await PermissionLoader.LoadForRolesAsync(_db, roles, cancellationToken);

        var accessToken = _tokens.GenerateAccessToken(user, roles, permissions);
        var (storedRefresh, plainRefresh) = _tokens.GenerateRefreshToken(user.Id);
        _db.RefreshTokens.Add(storedRefresh);
        await _db.SaveChangesAsync(cancellationToken);

        return Result<AuthResponse>.Success(new AuthResponse(
            accessToken, plainRefresh, _clock.UtcNow.AddMinutes(15),
            user.Id, user.FullName, user.Email!, roles.ToList()));
    }
}
