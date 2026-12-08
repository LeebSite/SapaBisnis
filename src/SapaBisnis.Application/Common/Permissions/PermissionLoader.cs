using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;

namespace SapaBisnis.Application.Common.Permissions;

// Satu-satunya tempat yang tahu cara memuat permission dari role.
// Dipakai Login, Register, dan Refresh supaya token selalu berisi
// permission yang sama, tidak ada yang tertinggal kosong.
public static class PermissionLoader
{
    public static async Task<List<string>> LoadForRolesAsync(
        IAppDbContext db,
        IEnumerable<string> roles,
        CancellationToken cancellationToken)
    {
        return await db.RolePermissions
            .Include(rp => rp.Role)
            .Include(rp => rp.Permission)
            .Where(rp => roles.Contains(rp.Role.Name!))
            .Select(rp => rp.Permission.Key)
            .Distinct()
            .ToListAsync(cancellationToken);
    }
}
