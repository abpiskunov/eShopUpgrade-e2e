#nullable enable

namespace eShopLegacyMVC.Identity;

public sealed class LegacyIdentityUser
{
    public string Id { get; set; } = null!;
    public string? Email { get; set; }
    public bool EmailConfirmed { get; set; }
    public string? PasswordHash { get; set; }
    public string? SecurityStamp { get; set; }
    public string? PhoneNumber { get; set; }
    public bool PhoneNumberConfirmed { get; set; }
    public bool TwoFactorEnabled { get; set; }
    public DateTime? LockoutEndDateUtc { get; set; }
    public bool LockoutEnabled { get; set; }
    public int AccessFailedCount { get; set; }
    public string UserName { get; set; } = null!;

    public ICollection<LegacyIdentityUserClaim> Claims { get; } = new List<LegacyIdentityUserClaim>();
    public ICollection<LegacyIdentityUserLogin> Logins { get; } = new List<LegacyIdentityUserLogin>();
    public ICollection<LegacyIdentityUserRole> Roles { get; } = new List<LegacyIdentityUserRole>();
}

public sealed class LegacyIdentityUserClaim
{
    public int Id { get; set; }
    public string UserId { get; set; } = null!;
    public string? ClaimType { get; set; }
    public string? ClaimValue { get; set; }
    public LegacyIdentityUser User { get; set; } = null!;
}

public sealed class LegacyIdentityUserLogin
{
    public string LoginProvider { get; set; } = null!;
    public string ProviderKey { get; set; } = null!;
    public string UserId { get; set; } = null!;
    public LegacyIdentityUser User { get; set; } = null!;
}

public sealed class LegacyIdentityRole
{
    public string Id { get; set; } = null!;
    public string Name { get; set; } = null!;
    public ICollection<LegacyIdentityUserRole> Users { get; } = new List<LegacyIdentityUserRole>();
}

public sealed class LegacyIdentityUserRole
{
    public string UserId { get; set; } = null!;
    public string RoleId { get; set; } = null!;
    public LegacyIdentityUser User { get; set; } = null!;
    public LegacyIdentityRole Role { get; set; } = null!;
}
