using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Identity.Infrastructure;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Identity.Application;

/// <summary>Either success or the field errors that stopped the change (each with its stable code).</summary>
public sealed record ChangePasswordOutcome(IDictionary<string, string[]>? Errors, string? Code)
{
    public static readonly ChangePasswordOutcome Changed = new(null, null);

    public bool Succeeded => Errors is null;
}

/// <summary>
/// Spec 0007, R-4…R-6: proves the current password through the login lockout counter, changes the
/// password, ends the user's other sessions and records the change — all in one transaction.
/// </summary>
public sealed class ChangePasswordHandler(
    IdentityDbContext db,
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn,
    RefreshTokenStore refreshTokens,
    IValidator<ChangePasswordInput> validator,
    DomainEventPublisher events,
    ModuleTransaction moduleTransaction,
    TimeProvider timeProvider)
{
    public const string WrongCurrentPassword = "Mevcut parola hatalı.";
    public const string SameAsCurrent = "Yeni parola mevcut paroladan farklı olmalıdır.";

    private const string CurrentField = "currentPassword";
    private const string NewField = "newPassword";

    /// <param name="currentSessionToken">The refresh token of the session making the change; it stays valid.</param>
    public async Task<ChangePasswordOutcome> HandleAsync(
        ChangePasswordInput input, Guid userId, string? currentSessionToken, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);

        var validation = await validator.ValidateAsync(input, cancellationToken);
        if (!validation.IsValid)
        {
            return new ChangePasswordOutcome(
                validation.Errors
                    .GroupBy(e => System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName))
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray(), StringComparer.Ordinal),
                "validation_failed");
        }

        var user = await users.FindByIdAsync(userId.ToString())
            ?? throw new InvalidOperationException("The signed-in user no longer exists.");

        // The same counter as login (spec 0007, R-5): failures count, a lock refuses even the right
        // password, success resets it. The open session itself is not touched (G3).
        var check = await signIn.CheckPasswordSignInAsync(user, input.CurrentPassword!, lockoutOnFailure: true);
        if (check.IsLockedOut)
        {
            return Fail(CurrentField, AuthErrors.Locked(await RemainingLockoutMinutesAsync(user)));
        }

        if (!check.Succeeded)
        {
            return Fail(CurrentField, new Error("wrong_current_password", WrongCurrentPassword));
        }

        // Only now, so a wrong current password never learns whether it equals the new one (plan 0007, R5).
        if (string.Equals(input.NewPassword, input.CurrentPassword, StringComparison.Ordinal))
        {
            return Fail(NewField, new Error("same_password", SameAsCurrent));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        using (moduleTransaction.Begin(transaction.GetDbTransaction()))
        {
            user.MustChangePassword = false; // spec 0006, R-6: saved with the new password, in this transaction
            var changed = await users.ChangePasswordAsync(user, input.CurrentPassword!, input.NewPassword!);
            if (!changed.Succeeded)
            {
                // The validator is stricter than Identity's options, so this is a programming error.
                throw new InvalidOperationException("Identity refused a password the validator accepted: " +
                    string.Join(", ", changed.Errors.Select(e => e.Code)));
            }

            var now = timeProvider.GetUtcNow();
            await refreshTokens.RevokeOtherSessionsAsync(user.Id, currentSessionToken, now, cancellationToken);
            await events.PublishAsync(new PasswordChanged(user.Id, now), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return ChangePasswordOutcome.Changed;
    }

    private static ChangePasswordOutcome Fail(string field, Error error) =>
        new(new Dictionary<string, string[]>(StringComparer.Ordinal) { [field] = [error.Message] }, error.Code);

    private async Task<int> RemainingLockoutMinutesAsync(AppUser user)
    {
        var end = await users.GetLockoutEndDateAsync(user) ?? timeProvider.GetUtcNow();
        var remaining = end - timeProvider.GetUtcNow();
        return Math.Max(1, (int)Math.Ceiling(remaining.TotalMinutes));
    }
}
