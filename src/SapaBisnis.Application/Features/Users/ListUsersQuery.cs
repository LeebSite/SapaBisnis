using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Domain.Identity;

namespace SapaBisnis.Application.Features.Users;

public record ListUsersQuery(PaginationParams Params) : IRequest<Result<PagedResult<UserDto>>>;

public class ListUsersQueryHandler : IRequestHandler<ListUsersQuery, Result<PagedResult<UserDto>>>
{
    private readonly UserManager<AppUser> _users;

    public ListUsersQueryHandler(UserManager<AppUser> users)
    {
        _users = users;
    }

    public async Task<Result<PagedResult<UserDto>>> Handle(ListUsersQuery request, CancellationToken cancellationToken)
    {
        var p = request.Params;
        var query = _users.Users.AsQueryable();

        if (!string.IsNullOrWhiteSpace(p.Search))
        {
            var search = p.Search.Trim();
            query = query.Where(u => u.FullName.Contains(search) || (u.Email != null && u.Email.Contains(search)));
        }

        var total = await query.CountAsync(cancellationToken);
        var users = await query
            .OrderBy(u => u.FullName)
            .Skip((p.Page - 1) * p.PageSize)
            .Take(p.PageSize)
            .ToListAsync(cancellationToken);

        var items = new List<UserDto>();
        foreach (var user in users)
        {
            var roles = await _users.GetRolesAsync(user);
            items.Add(UserDto.From(user, roles.ToList()));
        }

        return Result<PagedResult<UserDto>>.Success(new PagedResult<UserDto>
        {
            Items = items,
            TotalCount = total,
            Page = p.Page,
            PageSize = p.PageSize
        });
    }
}
