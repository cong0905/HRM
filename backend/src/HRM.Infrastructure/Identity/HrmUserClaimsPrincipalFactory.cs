using Microsoft.Data.SqlClient;
using System.Security.Claims;
using HRM.Next.Application.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace HRM.Next.Infrastructure.Identity;

public sealed class HrmUserClaimsPrincipalFactory(
    UserManager<HrmUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    IOptions<IdentityOptions> options, IOptions<DatabaseOptions> database)
    : UserClaimsPrincipalFactory<HrmUser, IdentityRole<Guid>>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(HrmUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        var roles = await UserManager.GetRolesAsync(user);
        var permissions = HrmPermissions.GetPermissionsForRoles(roles);
        if (roles.Contains(HrmRoles.SystemAdmin, StringComparer.OrdinalIgnoreCase) &&
            new SqlConnectionStringBuilder(database.Value.ConnectionString).InitialCatalog.StartsWith("HRM_Desktop_Demo_", StringComparison.OrdinalIgnoreCase))
            permissions = permissions.Concat(HrmPermissions.DesktopAdminPermissions).Distinct().ToArray();
        foreach (var permission in permissions)
        {
            if (!identity.HasClaim("permission", permission))
            {
                identity.AddClaim(new Claim("permission", permission));
            }
        }
        return identity;
    }
}

