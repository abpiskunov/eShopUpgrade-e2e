using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace eShopLegacyMVC.Identity;

#nullable enable

public sealed class LegacyUserStore :
    IUserStore<ApplicationUser>,
    IUserPasswordStore<ApplicationUser>,
    IUserSecurityStampStore<ApplicationUser>,
    IUserEmailStore<ApplicationUser>,
    IUserLockoutStore<ApplicationUser>,
    IUserTwoFactorStore<ApplicationUser>,
    IUserPhoneNumberStore<ApplicationUser>,
    IUserClaimStore<ApplicationUser>,
    IUserRoleStore<ApplicationUser>
{
    private readonly LegacyIdentityDbContext _context;
    private readonly IdentityErrorDescriber _errorDescriber;
    private bool _disposed;

    public LegacyUserStore(LegacyIdentityDbContext context, IdentityErrorDescriber? errorDescriber = null)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _errorDescriber = errorDescriber ?? new IdentityErrorDescriber();
    }

    public void Dispose()
    {
        _disposed = true;
    }

    public async Task<IdentityResult> CreateAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(user);
        cancellationToken.ThrowIfCancellationRequested();

        var userName = user.UserName ?? user.Email;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return IdentityResult.Failed(_errorDescriber.InvalidUserName(userName ?? string.Empty));
        }

        var normalizedEmail = Normalize(user.Email);
        if (!string.IsNullOrEmpty(normalizedEmail))
        {
            var duplicateEmail = await _context.Users
                .AsNoTracking()
                .AnyAsync(u => u.Email != null && u.Email.ToUpper() == normalizedEmail, cancellationToken)
                .ConfigureAwait(false);
            if (duplicateEmail)
            {
                return IdentityResult.Failed(_errorDescriber.DuplicateEmail(user.Email!));
            }
        }

        var normalizedUserName = Normalize(userName);
        var duplicateUserName = await _context.Users
            .AsNoTracking()
            .AnyAsync(u => u.UserName != null && u.UserName.ToUpper() == normalizedUserName, cancellationToken)
            .ConfigureAwait(false);
        if (duplicateUserName)
        {
            return IdentityResult.Failed(_errorDescriber.DuplicateUserName(userName));
        }

        user.Id ??= Guid.NewGuid().ToString();
        user.UserName = userName;
        user.NormalizedUserName = normalizedUserName;
        user.NormalizedEmail = normalizedEmail;
        user.SecurityStamp ??= Guid.NewGuid().ToString("N");

        var entity = new LegacyIdentityUser
        {
            Id = user.Id
        };

        UpdateEntity(entity, user);
        _context.Users.Add(entity);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return IdentityResult.Success;
    }

    public async Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(user);
        cancellationToken.ThrowIfCancellationRequested();

        var entity = await _context.Users.FirstOrDefaultAsync(u => u.Id == user.Id, cancellationToken)
            .ConfigureAwait(false);

        if (entity is null)
        {
            return IdentityResult.Failed(UserNotFound(user.Id));
        }

        UpdateEntity(entity, user);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return IdentityResult.Success;
    }

    public async Task<IdentityResult> DeleteAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(user);
        cancellationToken.ThrowIfCancellationRequested();

        var entity = await _context.Users.FirstOrDefaultAsync(u => u.Id == user.Id, cancellationToken)
            .ConfigureAwait(false);

        if (entity is not null)
        {
            _context.Users.Remove(entity);
            await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return IdentityResult.Success;
    }

    public Task<string> GetUserIdAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (string.IsNullOrEmpty(user.Id))
        {
            throw new InvalidOperationException("User identifier cannot be null.");
        }

        return Task.FromResult(user.Id);
    }

    public Task<string?> GetUserNameAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult(user.UserName);
    }

    public Task SetUserNameAsync(ApplicationUser user, string? userName, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        user.UserName = userName;
        user.NormalizedUserName = Normalize(userName);
        return Task.CompletedTask;
    }

    public Task<string?> GetNormalizedUserNameAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult(user.NormalizedUserName);
    }

    public Task SetNormalizedUserNameAsync(ApplicationUser user, string? normalizedName, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        user.NormalizedUserName = normalizedName;
        return Task.CompletedTask;
    }

    public async Task<ApplicationUser?> FindByIdAsync(string userId, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        var entity = await _context.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            .ConfigureAwait(false);

        return entity is null ? null : ToModel(entity);
    }

    public async Task<ApplicationUser?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        var entity = await _context.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserName != null && u.UserName.ToUpper() == normalizedUserName, cancellationToken)
            .ConfigureAwait(false);

        return entity is null ? null : ToModel(entity);
    }

    public Task SetPasswordHashAsync(ApplicationUser user, string? passwordHash, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        user.PasswordHash = passwordHash;
        return Task.CompletedTask;
    }

    public Task<string?> GetPasswordHashAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult(user.PasswordHash);
    }

    public Task<bool> HasPasswordAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult(!string.IsNullOrEmpty(user.PasswordHash));
    }

    public Task SetSecurityStampAsync(ApplicationUser user, string? stamp, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        user.SecurityStamp = stamp;
        return Task.CompletedTask;
    }

    public Task<string?> GetSecurityStampAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult(user.SecurityStamp);
    }

    public Task SetEmailAsync(ApplicationUser user, string? email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        user.Email = email;
        user.NormalizedEmail = Normalize(email);
        return Task.CompletedTask;
    }

    public Task<string?> GetEmailAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult(user.Email);
    }

    public Task<bool> GetEmailConfirmedAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult(user.EmailConfirmed);
    }

    public Task SetEmailConfirmedAsync(ApplicationUser user, bool confirmed, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        user.EmailConfirmed = confirmed;
        return Task.CompletedTask;
    }

    public async Task<ApplicationUser?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        var entity = await _context.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email != null && u.Email.ToUpper() == normalizedEmail, cancellationToken)
            .ConfigureAwait(false);

        return entity is null ? null : ToModel(entity);
    }

    public Task<string?> GetNormalizedEmailAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult(user.NormalizedEmail);
    }

    public Task SetNormalizedEmailAsync(ApplicationUser user, string? normalizedEmail, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        user.NormalizedEmail = normalizedEmail;
        return Task.CompletedTask;
    }

    public Task<DateTimeOffset?> GetLockoutEndDateAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult(user.LockoutEnd);
    }

    public Task SetLockoutEndDateAsync(ApplicationUser user, DateTimeOffset? lockoutEnd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        user.LockoutEnd = lockoutEnd;
        return Task.CompletedTask;
    }

    public Task<int> IncrementAccessFailedCountAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        user.AccessFailedCount++;
        return Task.FromResult(user.AccessFailedCount);
    }

    public Task ResetAccessFailedCountAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        user.AccessFailedCount = 0;
        return Task.CompletedTask;
    }

    public Task<int> GetAccessFailedCountAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult(user.AccessFailedCount);
    }

    public Task<bool> GetLockoutEnabledAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult(user.LockoutEnabled);
    }

    public Task SetLockoutEnabledAsync(ApplicationUser user, bool enabled, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        user.LockoutEnabled = enabled;
        return Task.CompletedTask;
    }

    public Task SetTwoFactorEnabledAsync(ApplicationUser user, bool enabled, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        user.TwoFactorEnabled = enabled;
        return Task.CompletedTask;
    }

    public Task<bool> GetTwoFactorEnabledAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult(user.TwoFactorEnabled);
    }

    public Task SetPhoneNumberAsync(ApplicationUser user, string? phoneNumber, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        user.PhoneNumber = phoneNumber;
        return Task.CompletedTask;
    }

    public Task<string?> GetPhoneNumberAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult(user.PhoneNumber);
    }

    public Task<bool> GetPhoneNumberConfirmedAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult(user.PhoneNumberConfirmed);
    }

    public Task SetPhoneNumberConfirmedAsync(ApplicationUser user, bool confirmed, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        user.PhoneNumberConfirmed = confirmed;
        return Task.CompletedTask;
    }

    public async Task<IList<Claim>> GetClaimsAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(user);
        cancellationToken.ThrowIfCancellationRequested();

        var claims = await _context.UserClaims.AsNoTracking()
            .Where(c => c.UserId == user.Id)
            .Select(c => new { c.ClaimType, c.ClaimValue })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return claims.Select(c => new Claim(c.ClaimType ?? string.Empty, c.ClaimValue ?? string.Empty)).ToList();
    }

    public async Task AddClaimsAsync(ApplicationUser user, IEnumerable<Claim> claims, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(claims);
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var claim in claims)
        {
            _context.UserClaims.Add(new LegacyIdentityUserClaim
            {
                UserId = user.Id!,
                ClaimType = claim.Type,
                ClaimValue = claim.Value
            });
        }

        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task ReplaceClaimAsync(ApplicationUser user, Claim claim, Claim newClaim, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(claim);
        ArgumentNullException.ThrowIfNull(newClaim);
        cancellationToken.ThrowIfCancellationRequested();

        var matches = await _context.UserClaims
            .Where(c => c.UserId == user.Id && c.ClaimType == claim.Type && c.ClaimValue == claim.Value)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var entry in matches)
        {
            entry.ClaimType = newClaim.Type;
            entry.ClaimValue = newClaim.Value;
        }

        if (matches.Count > 0)
        {
            await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task RemoveClaimsAsync(ApplicationUser user, IEnumerable<Claim> claims, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(claims);
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var claim in claims)
        {
            var entries = await _context.UserClaims
                .Where(c => c.UserId == user.Id && c.ClaimType == claim.Type && c.ClaimValue == claim.Value)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            if (entries.Count > 0)
            {
                _context.UserClaims.RemoveRange(entries);
            }
        }

        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IList<ApplicationUser>> GetUsersForClaimAsync(Claim claim, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(claim);
        cancellationToken.ThrowIfCancellationRequested();

        var users = await _context.UserClaims.AsNoTracking()
            .Where(c => c.ClaimType == claim.Type && c.ClaimValue == claim.Value)
            .Join(_context.Users.AsNoTracking(),
                c => c.UserId,
                u => u.Id,
                (_, u) => u)
            .Select(u => ToModel(u))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return users;
    }

    public async Task AddToRoleAsync(ApplicationUser user, string roleName, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(user);
        ArgumentException.ThrowIfNullOrWhiteSpace(roleName);
        cancellationToken.ThrowIfCancellationRequested();

        var role = await FindRoleByNameAsync(roleName, cancellationToken).ConfigureAwait(false);
        if (role is null)
        {
            throw new InvalidOperationException($"Role '{roleName}' does not exist.");
        }

        var exists = await _context.UserRoles
            .AnyAsync(ur => ur.UserId == user.Id && ur.RoleId == role.Id, cancellationToken)
            .ConfigureAwait(false);

        if (exists)
        {
            return;
        }

        _context.UserRoles.Add(new LegacyIdentityUserRole
        {
            UserId = user.Id ?? throw new InvalidOperationException("User identifier is required."),
            RoleId = role.Id
        });

        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task RemoveFromRoleAsync(ApplicationUser user, string roleName, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(user);
        ArgumentException.ThrowIfNullOrWhiteSpace(roleName);
        cancellationToken.ThrowIfCancellationRequested();

        var role = await FindRoleByNameAsync(roleName, cancellationToken).ConfigureAwait(false);
        if (role is null)
        {
            return;
        }

        var assignments = await _context.UserRoles
            .Where(ur => ur.UserId == user.Id && ur.RoleId == role.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (assignments.Count == 0)
        {
            return;
        }

        _context.UserRoles.RemoveRange(assignments);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IList<string>> GetRolesAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(user);
        cancellationToken.ThrowIfCancellationRequested();

        var roles = await _context.UserRoles.AsNoTracking()
            .Where(ur => ur.UserId == user.Id)
            .Join(_context.Roles.AsNoTracking(),
                ur => ur.RoleId,
                role => role.Id,
                (_, role) => role.Name)
            .Where(name => name != null)
            .Select(name => name!)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return roles;
    }

    public async Task<bool> IsInRoleAsync(ApplicationUser user, string roleName, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(user);
        ArgumentException.ThrowIfNullOrWhiteSpace(roleName);
        cancellationToken.ThrowIfCancellationRequested();

        var role = await FindRoleByNameAsync(roleName, cancellationToken).ConfigureAwait(false);
        if (role is null)
        {
            return false;
        }

        return await _context.UserRoles.AsNoTracking()
            .AnyAsync(ur => ur.UserId == user.Id && ur.RoleId == role.Id, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IList<ApplicationUser>> GetUsersInRoleAsync(string roleName, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(roleName);
        cancellationToken.ThrowIfCancellationRequested();

        var role = await FindRoleByNameAsync(roleName, cancellationToken).ConfigureAwait(false);
        if (role is null)
        {
            return Array.Empty<ApplicationUser>();
        }

        var users = await _context.UserRoles.AsNoTracking()
            .Where(ur => ur.RoleId == role.Id)
            .Join(_context.Users.AsNoTracking(),
                ur => ur.UserId,
                user => user.Id,
                (_, user) => user)
            .Select(user => ToModel(user))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return users;
    }

    private static ApplicationUser ToModel(LegacyIdentityUser entity)
    {
        return new ApplicationUser
        {
            Id = entity.Id,
            UserName = entity.UserName,
            NormalizedUserName = Normalize(entity.UserName),
            Email = entity.Email,
            NormalizedEmail = Normalize(entity.Email),
            EmailConfirmed = entity.EmailConfirmed,
            PasswordHash = entity.PasswordHash,
            SecurityStamp = entity.SecurityStamp,
            PhoneNumber = entity.PhoneNumber,
            PhoneNumberConfirmed = entity.PhoneNumberConfirmed,
            TwoFactorEnabled = entity.TwoFactorEnabled,
            LockoutEnabled = entity.LockoutEnabled,
            LockoutEnd = entity.LockoutEndDateUtc.HasValue
                ? new DateTimeOffset(DateTime.SpecifyKind(entity.LockoutEndDateUtc.Value, DateTimeKind.Utc))
                : null,
            AccessFailedCount = entity.AccessFailedCount
        };
    }

    private static void UpdateEntity(LegacyIdentityUser destination, ApplicationUser source)
    {
        destination.Email = source.Email;
        destination.EmailConfirmed = source.EmailConfirmed;
        destination.PasswordHash = source.PasswordHash;
        destination.SecurityStamp = source.SecurityStamp ?? Guid.NewGuid().ToString("N");
        destination.PhoneNumber = source.PhoneNumber;
        destination.PhoneNumberConfirmed = source.PhoneNumberConfirmed;
        destination.TwoFactorEnabled = source.TwoFactorEnabled;
        destination.LockoutEnabled = source.LockoutEnabled;
        destination.LockoutEndDateUtc = source.LockoutEnd?.UtcDateTime;
        destination.AccessFailedCount = source.AccessFailedCount;
        destination.UserName = source.UserName ?? source.Email ?? throw new InvalidOperationException("Username is required.");
    }

    private static string? Normalize(string? value) => value?.ToUpperInvariant();

    private Task<LegacyIdentityRole?> FindRoleByNameAsync(string roleName, CancellationToken cancellationToken)
    {
        var normalizedRoleName = Normalize(roleName);
        return _context.Roles
            .FirstOrDefaultAsync(role => role.Name != null && role.Name.ToUpper() == normalizedRoleName, cancellationToken);
    }

    private static IdentityError UserNotFound(string? userId)
    {
        var value = string.IsNullOrWhiteSpace(userId) ? "User" : $"User '{userId}'";
        return new IdentityError
        {
            Code = "UserNotFound",
            Description = $"{value} does not exist."
        };
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(GetType().Name);
        }
    }
}
