using Microsoft.EntityFrameworkCore;

namespace eShopLegacyMVC.Identity;

public sealed class LegacyIdentityDbContext : DbContext
{
    public LegacyIdentityDbContext(DbContextOptions<LegacyIdentityDbContext> options)
        : base(options)
    {
    }

    public DbSet<LegacyIdentityUser> Users => Set<LegacyIdentityUser>();
    public DbSet<LegacyIdentityUserClaim> UserClaims => Set<LegacyIdentityUserClaim>();
    public DbSet<LegacyIdentityUserLogin> UserLogins => Set<LegacyIdentityUserLogin>();
    public DbSet<LegacyIdentityRole> Roles => Set<LegacyIdentityRole>();
    public DbSet<LegacyIdentityUserRole> UserRoles => Set<LegacyIdentityUserRole>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var user = modelBuilder.Entity<LegacyIdentityUser>();
        user.ToTable("AspNetUsers");
        user.HasKey(u => u.Id);
        user.Property(u => u.Id).HasMaxLength(128);
        user.Property(u => u.Email).HasMaxLength(256);
        user.Property(u => u.UserName).IsRequired().HasMaxLength(256);
        user.Property(u => u.LockoutEndDateUtc).HasColumnType("datetime");
        user.HasIndex(u => u.UserName).HasDatabaseName("UserNameIndex").IsUnique();
        user.HasIndex(u => u.Email).HasDatabaseName("EmailIndex");

        var claim = modelBuilder.Entity<LegacyIdentityUserClaim>();
        claim.ToTable("AspNetUserClaims");
        claim.HasKey(c => c.Id);
        claim.Property(c => c.UserId).HasMaxLength(128).IsRequired();
        claim.HasOne(c => c.User)
             .WithMany(u => u.Claims)
             .HasForeignKey(c => c.UserId)
             .OnDelete(DeleteBehavior.Cascade);

        var login = modelBuilder.Entity<LegacyIdentityUserLogin>();
        login.ToTable("AspNetUserLogins");
        login.HasKey(l => new { l.LoginProvider, l.ProviderKey, l.UserId });
        login.Property(l => l.LoginProvider).HasMaxLength(128);
        login.Property(l => l.ProviderKey).HasMaxLength(128);
        login.Property(l => l.UserId).HasMaxLength(128);
        login.HasOne(l => l.User)
             .WithMany(u => u.Logins)
             .HasForeignKey(l => l.UserId)
             .OnDelete(DeleteBehavior.Cascade);

        var role = modelBuilder.Entity<LegacyIdentityRole>();
        role.ToTable("AspNetRoles");
        role.HasKey(r => r.Id);
        role.Property(r => r.Id).HasMaxLength(128);
        role.Property(r => r.Name).IsRequired().HasMaxLength(256);
        role.HasIndex(r => r.Name).HasDatabaseName("RoleNameIndex").IsUnique();

        var userRole = modelBuilder.Entity<LegacyIdentityUserRole>();
        userRole.ToTable("AspNetUserRoles");
        userRole.HasKey(ur => new { ur.UserId, ur.RoleId });
        userRole.Property(ur => ur.UserId).HasMaxLength(128);
        userRole.Property(ur => ur.RoleId).HasMaxLength(128);
        userRole.HasOne(ur => ur.User)
                .WithMany(u => u.Roles)
                .HasForeignKey(ur => ur.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        userRole.HasOne(ur => ur.Role)
                .WithMany(r => r.Users)
                .HasForeignKey(ur => ur.RoleId)
                .OnDelete(DeleteBehavior.Cascade);
    }
}
