using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Identity.Domain;
using TalepYonetim.Identity.Infrastructure;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Identity.Application;

/// <summary>The outcome of a user-administration write: the user as it is now, field errors, or a business error.</summary>
public sealed record UserWriteOutcome(UserDetailView? User, IDictionary<string, string[]>? Errors, Error? Failure)
{
    public static UserWriteOutcome Done(UserDetailView user) => new(user, null, null);

    public static UserWriteOutcome Invalid(IDictionary<string, string[]> errors) => new(null, errors, null);

    public static UserWriteOutcome Refused(Error error) => new(null, null, error);
}

/// <summary>
/// Spec 0005, R-4 / R-6 / R-7 / R-8: edits a user's name, department and roles. One transaction holds the
/// user-administration lock, the version check, the lock-out guard, the change, the end of the user's
/// sessions and the audit entry; any failure rolls all of it back.
/// </summary>
public sealed class UpdateUserHandler(
    IdentityDbContext db,
    IValidator<UpdateUserInput> validator,
    RefreshTokenStore refreshTokens,
    UserDetailQuery details,
    DomainEventPublisher events,
    ModuleTransaction moduleTransaction,
    TimeProvider timeProvider)
{
    public async Task<UserWriteOutcome> HandleAsync(Guid userId, UpdateUserInput input, Guid actorId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var validation = await validator.ValidateAsync(input, cancellationToken);
        if (!validation.IsValid)
        {
            return UserWriteOutcome.Invalid(validation.Errors
                .GroupBy(e => System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName))
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray(), StringComparer.Ordinal));
        }

        var newDepartment = await db.Departments.AsNoTracking().SingleOrDefaultAsync(d => d.Id == Guid.Parse(input.DepartmentId!), cancellationToken);
        if (newDepartment is null)
        {
            return UserWriteOutcome.Invalid(new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                ["departmentId"] = [ValidationMessages.InvalidChoice],
            });
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        using (moduleTransaction.Begin(transaction.GetDbTransaction()))
        {
            await UserAdministrationLock.AcquireAsync(db, cancellationToken);
            if (!await UserAdministrationLock.IsActiveAdminAsync(db, actorId, cancellationToken))
            {
                return UserWriteOutcome.Refused(UserAdminErrors.NotAllowed);
            }

            var user = await UserAdministrationLock.FindUserForUpdateAsync(db, userId, cancellationToken);
            if (user is null)
            {
                return UserWriteOutcome.Refused(UserAdminErrors.NotFound);
            }

            if (!string.Equals(user.AdminVersion.ToString(), input.Version, StringComparison.Ordinal))
            {
                return UserWriteOutcome.Refused(UserAdminErrors.ConcurrentModification);
            }

            var rolesBefore = (await UserListQuery.RolesOfAsync(db, [user.Id], cancellationToken)).GetValueOrDefault(user.Id, []);
            var departmentBefore = await db.Departments.AsNoTracking().SingleAsync(d => d.Id == user.DepartmentId, cancellationToken);
            var change = UserChange.Between(
                new UserSnapshot(user.FullName, user.DepartmentId, departmentBefore.Name, rolesBefore),
                new UserSnapshot(input.FullName!.Trim(), newDepartment.Id, newDepartment.Name, Roles.InCanonicalOrder(input.Roles!.Select(r => r!))));
            if (!change.HasChanges)
            {
                return UserWriteOutcome.Done((await details.ExecuteAsync(user.Id, cancellationToken))!);
            }

            var activeAdmins = await UserAdministrationLock.CountActiveAdminsAsync(db, cancellationToken);
            var violation = UserAdministrationRules.CheckRoleChange(
                actorId, user.Id, user.IsActive, change.Before.Roles, change.After.Roles, activeAdmins);
            if (violation is { } refused)
            {
                return UserWriteOutcome.Refused(UserAdminErrors.For(refused));
            }

            user.FullName = change.After.FullName;
            user.DepartmentId = change.After.DepartmentId;
            user.AdminVersion = Guid.NewGuid();
            user.ConcurrencyStamp = Guid.NewGuid().ToString(); // a UserManager write still holding the old row now fails instead of undoing this
            await ReplaceRolesAsync(user.Id, change.Before.Roles, change.After.Roles, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            if (change.EndsSessions)
            {
                await refreshTokens.RevokeAllForUserAsync(user.Id, cancellationToken);
            }

            await events.PublishAsync(new UserUpdated(user.Id, actorId, change.Describe(), timeProvider.GetUtcNow()), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return UserWriteOutcome.Done((await details.ExecuteAsync(userId, cancellationToken))!);
    }

    private async Task ReplaceRolesAsync(Guid userId, IReadOnlyList<string> before, IReadOnlyList<string> after, CancellationToken cancellationToken)
    {
        var removed = before.Except(after, StringComparer.Ordinal).ToArray();
        var added = after.Except(before, StringComparer.Ordinal).ToArray();
        var roleIds = await db.Roles.AsNoTracking()
            .Where(r => removed.Contains(r.Name!) || added.Contains(r.Name!))
            .ToDictionaryAsync(r => r.Name!, r => r.Id, StringComparer.Ordinal, cancellationToken);

        foreach (var name in removed)
        {
            var link = await db.UserRoles.SingleAsync(ur => ur.UserId == userId && ur.RoleId == roleIds[name], cancellationToken);
            db.UserRoles.Remove(link);
        }

        foreach (var name in added)
        {
            db.UserRoles.Add(new AppUserRole { UserId = userId, RoleId = roleIds[name] });
        }
    }
}

/// <summary>
/// Serialises user-administration writes (plan 0005, Risk 2): the active-Admin count and the change are
/// made under one transaction-scoped advisory lock, so two concurrent changes cannot both see "two
/// Admins". Writes are rare, so running them one at a time costs nothing.
/// </summary>
internal static class UserAdministrationLock
{
    /// <summary>An arbitrary, fixed key ("TALEPUSR" in ASCII) that only user-administration writes take.</summary>
    private const long Key = 0x54414C4550555352;

    // Parameterised raw SQL (docs/security.md, Input & output): EF Core has no advisory-lock operator.
    public static Task AcquireAsync(IdentityDbContext db, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({Key})", cancellationToken);

    /// <summary>
    /// The user, row-locked until the transaction ends: a login or password change of the same user
    /// waits instead of committing between this read and the save, which would fail it with a
    /// concurrency error (review 0005 round 1, L-1). <c>FOR NO KEY UPDATE</c>, not <c>FOR UPDATE</c>: it still
    /// serialises every write of the row, but lets a refresh insert its successor token, whose foreign-key
    /// check takes <c>FOR KEY SHARE</c> on this row while it holds the old token the caller is about to lock
    /// (bug fix B-15/B-20, review round 1, M-1: a deadlock otherwise).
    /// </summary>
    // Parameterised raw SQL (docs/security.md, Input & output): EF Core has no row-lock operator.
    public static Task<AppUser?> FindUserForUpdateAsync(IdentityDbContext db, Guid userId, CancellationToken cancellationToken) =>
        db.Users.FromSql($"SELECT * FROM identity.\"user\" WHERE id = {userId} FOR NO KEY UPDATE").SingleOrDefaultAsync(cancellationToken);

    /// <summary>
    /// Whether <paramref name="actorId"/> is, now, an active Admin. The access token still carries the
    /// permission for up to 15 minutes after a deactivation or a lost Admin role; a write must not let
    /// such a user undo that or hand out roles (review 0005 round 1, M-1).
    /// </summary>
    public static Task<bool> IsActiveAdminAsync(IdentityDbContext db, Guid actorId, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(
            u => u.Id == actorId && u.IsActive
                && db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.Admin)),
            cancellationToken);

    /// <summary>Active users holding the Admin role.</summary>
    public static Task<int> CountActiveAdminsAsync(IdentityDbContext db, CancellationToken cancellationToken) =>
        db.Users.CountAsync(
            u => u.IsActive && db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.Admin)),
            cancellationToken);
}
