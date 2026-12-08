using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Identity;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Common.Permissions;
using SapaBisnis.Domain.Identity;

namespace SapaBisnis.Application.Features.Auth;

public record RegisterCommand(string FullName, string Email, string Password) : IRequest<Result<AuthResponse>>;

public class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(100);
    }
}

public class RegisterCommandHandler : IRequestHandler<RegisterCommand, Result<AuthResponse>>
{
    private readonly UserManager<AppUser> _users;
    private readonly ITokenService _tokens;
    private readonly IAppDbContext _db;
    private readonly IDateTimeService _clock;

    public RegisterCommandHandler(UserManager<AppUser> users, ITokenService tokens, IAppDbContext db, IDateTimeService clock)
    {
        _users = users;
        _tokens = tokens;
        _db = db;
        _clock = clock;
    }

    public async Task<Result<AuthResponse>> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        var existing = await _users.FindByEmailAsync(request.Email);
        if (existing is not null)
        {
            return Result<AuthResponse>.Failure(Error.Conflict("Email sudah terdaftar."));
        }

        var user = new AppUser { UserName = request.Email, Email = request.Email, FullName = request.FullName };
        var created = await _users.CreateAsync(user, request.Password);
        if (!created.Succeeded)
        {
            return Result<AuthResponse>.Failure(Error.Validation(string.Join("; ", created.Errors.Select(e => e.Description))));
        }

        await _users.AddToRoleAsync(user, "User");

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
