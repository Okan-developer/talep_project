using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Identity.Domain;
using TalepYonetim.Identity.Infrastructure;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Identity.Application;

/// <summary>
/// Spec 0005, R-5 / R-6 / R-7 / R-8: deactivates or reactivates a user. Nothing is deleted; a deactivation
/// ends the user's open sessions. Same transaction, lock, version check and audit as an edit.
/// </summary>
public sealed class SetUserActiveHandler(
    IdentityDbContext db,
    RefreshTokenStore refreshTokens,
    UserDetailQuery details,
    DomainEventPublisher events,
    ModuleTransaction moduleTransaction,
    TimeProvider timeProvider)
{
    public async Task<UserWriteOutcome> HandleAsync(
        Guid userId, bool activate, SetUserActiveInput input, Guid actorId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.Version))
        {
            return UserWriteOutcome.Invalid(new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                ["version"] = [ValidationMessages.RequiredField],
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

            if (user.IsActive == activate)
            {
                return UserWriteOutcome.Done((await details.ExecuteAsync(user.Id, cancellationToken))!);
            }

            if (!activate)
            {
                var roles = (await UserListQuery.RolesOfAsync(db, [user.Id], cancellationToken)).GetValueOrDefault(user.Id, []);
                var violation = UserAdministrationRules.CheckDeactivation(
                    actorId,
                    user.Id,
                    roles.Contains(Roles.Admin, StringComparer.Ordinal),
                    await UserAdministrationLock.CountActiveAdminsAsync(db, cancellationToken));
                if (violation is { } refused)
                {
                    return UserWriteOutcome.Refused(UserAdminErrors.For(refused));
                }
            }

            user.IsActive = activate;
            user.AdminVersion = Guid.NewGuid();
            user.ConcurrencyStamp = Guid.NewGuid().ToString(); // a UserManager write still holding the old row now fails instead of undoing this
            await db.SaveChangesAsync(cancellationToken);
            if (!activate)
            {
                await refreshTokens.RevokeAllForUserAsync(user.Id, cancellationToken);
            }

            await events.PublishAsync(
                new UserActivationChanged(user.Id, actorId, activate, UserChange.DescribeActivation(activate), timeProvider.GetUtcNow()),
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return UserWriteOutcome.Done((await details.ExecuteAsync(userId, cancellationToken))!);
    }
}
