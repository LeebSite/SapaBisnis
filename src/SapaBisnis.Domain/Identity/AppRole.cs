using Microsoft.AspNetCore.Identity;

namespace SapaBisnis.Domain.Identity;

public class AppRole : IdentityRole<Guid>
{
    public string? Description { get; set; }
    public ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();
}
