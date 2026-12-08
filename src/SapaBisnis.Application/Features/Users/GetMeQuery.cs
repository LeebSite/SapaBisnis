using MediatR;
using Microsoft.AspNetCore.Identity;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Identity;

namespace SapaBisnis.Application.Features.Users;

public record GetMeQuery : IRequest<Result<UserDto>>;

public class GetMeQueryHandler : IRequestHandler<GetMeQuery, Result<UserDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly UserManager<AppUser> _users;

    public GetMeQueryHandler(ICurrentUserService currentUser, UserManager<AppUser> users)
    {
        _currentUser = currentUser;
        _users = users;
    }

    public async Task<Result<UserDto>> Handle(GetMeQuery request, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is null)
        {
            return Result<UserDto>.Failure(Error.Unauthorized());
        }

        var user = await _users.FindByIdAsync(_currentUser.UserId.Value.ToString());
        if (user is null)
        {
            return Result<UserDto>.Failure(Error.NotFound("Pengguna tidak ditemukan."));
        }

        var roles = await _users.GetRolesAsync(user);
        return Result<UserDto>.Success(UserDto.From(user, roles.ToList()));
    }
}
