using SapaBisnis.Domain.Common;

namespace SapaBisnis.Domain.Identity;

public class Permission : BaseEntity
{
    public string Key { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();
}
