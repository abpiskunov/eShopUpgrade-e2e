using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace eShopLegacyMVC.Identity;

public sealed class LegacyUserClaimsPrincipalFactory : UserClaimsPrincipalFactory<ApplicationUser>
{
    public LegacyUserClaimsPrincipalFactory(
        UserManager<ApplicationUser> userManager,
        IOptions<IdentityOptions> optionsAccessor)
        : base(userManager, optionsAccessor)
    {
    }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var identity = await base.GenerateClaimsAsync(user).ConfigureAwait(false);
        if (UserManager.SupportsUserRole)
        {
            var roles = await UserManager.GetRolesAsync(user).ConfigureAwait(false);
            foreach (var role in roles)
            {
                identity.AddClaim(new Claim(Options.ClaimsIdentity.RoleClaimType, role));
            }
        }

        return identity;
    }
}
