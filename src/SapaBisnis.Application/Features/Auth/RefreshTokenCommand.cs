using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Common.Permissions;
using SapaBisnis.Domain.Identity;

namespace SapaBisnis.Application.Features.Auth;

public record RefreshTokenCommand(string RefreshToken) : IRequest<Result<AuthResponse>>;

public class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenCommandValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty();
    }
}

public class RefreshTokenCommandHandler : IRequestHandler<RefreshTokenCommand, Result<AuthResponse>>
{
    private readonly UserManager<AppUser> _users;
    private readonly ITokenService _tokens;
    private readonly IAppDbContext _db;
    private readonly IDateTimeService _clock;

    public RefreshTokenCommandHandler(UserManager<AppUser> users, ITokenService tokens, IAppDbContext db, IDateTimeService clock)
    {
        _users = users;
        _tokens = tokens;
        _db = db;
        _clock = clock;
    }

    public async Task<Result<AuthResponse>> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        // Di database hanya tersimpan hash, jadi token dari client
        // harus di-hash dulu sebelum dicari.
        var hash = _tokens.ComputeRefreshTokenHash(request.RefreshToken);
        var stored = await _db.RefreshTokens
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Token == hash, cancellationToken);

        if (stored is null || !stored.IsActive)
        {
            return Result<AuthResponse>.Failure(Error.Unauthorized("Refresh token tidak valid."));
        }

        var user = stored.User;
        stored.RevokedAt = _clock.UtcNow;

        var roles = await _users.GetRolesAsync(user);
        var permissions = await PermissionLoader.LoadForRolesAsync(_db, roles, cancellationToken);
        var accessToken = _tokens.GenerateAccessToken(user, roles, permissions);
        var (newStoredRefresh, newPlainRefresh) = _tokens.GenerateRefreshToken(user.Id);
        _db.RefreshTokens.Add(newStoredRefresh);
        await _db.SaveChangesAsync(cancellationToken);

        return Result<AuthResponse>.Success(new AuthResponse(
            accessToken, newPlainRefresh, _clock.UtcNow.AddMinutes(15),
            user.Id, user.FullName, user.Email!, roles.ToList()));
    }
}
