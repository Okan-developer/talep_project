using Microsoft.EntityFrameworkCore;
using TalepYonetim.Identity.Domain;

namespace TalepYonetim.Identity.Infrastructure;

/// <summary>Outcome of presenting a refresh token.</summary>
public sealed record RotationOutcome(RefreshTokenUse Use, Guid? UserId, string? NewValue, DateTimeOffset? NewExpiresAt);

/// <summary>Persists refresh-token chains: issue, rotate (with reuse detection) and revoke (spec 0002, R-6 / R-7).</summary>
public sealed class RefreshTokenStore(IdentityDbContext db, TimeProvider timeProvider)
{
    /// <summary>How long a just-rotated token still names the session to keep on a password change (spec 0007, R-6).</summary>
    public static readonly TimeSpan RotationGrace = TimeSpan.FromSeconds(30);

    /// <summary>How long the rows of an ended session are kept after it ended (spec 0027, K1).</summary>
    public static readonly TimeSpan EndedRetention = TimeSpan.FromDays(7);

    public async Task<(string Value, DateTimeOffset ExpiresAt)> StartSessionAsync(Guid userId, CancellationToken cancellationToken)
    {
        var value = TokenService.NewRefreshTokenValue();
        var token = RefreshToken.StartFamily(userId, TokenService.Hash(value), timeProvider.GetUtcNow());
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync(cancellationToken);
        return (value, token.ExpiresAt);
    }

    public async Task<RotationOutcome> RotateAsync(string value, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var token = await FindForUpdateAsync(value, cancellationToken);
        if (token is null)
        {
            return new RotationOutcome(RefreshTokenUse.Revoked, null, null, null);
        }

        var now = timeProvider.GetUtcNow();
        var use = token.Classify(now);
        if (use == RefreshTokenUse.Reused)
        {
            await RevokeFamilyAsync(token.FamilyId, now, cancellationToken);
        }

        if (use != RefreshTokenUse.Valid)
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new RotationOutcome(use, token.UserId, null, null);
        }

        var successorValue = TokenService.NewRefreshTokenValue();
        var successor = token.Rotate(TokenService.Hash(successorValue), now);
        db.RefreshTokens.Add(successor);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new RotationOutcome(RefreshTokenUse.Valid, token.UserId, successorValue, successor.ExpiresAt);
    }

    /// <summary>Ends the session (the whole family) the token belongs to. An unknown token is ignored.</summary>
    public async Task RevokeSessionAsync(string value, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var token = await FindForUpdateAsync(value, cancellationToken);
        if (token is not null)
        {
            await RevokeFamilyAsync(token.FamilyId, timeProvider.GetUtcNow(), cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>
    /// Spec 0005, R-6: ends every open session of <paramref name="userId"/> (a role or department change,
    /// a deactivation). Runs in the caller's transaction, so it commits or rolls back with the change.
    /// </summary>
    public Task RevokeAllForUserAsync(Guid userId, CancellationToken cancellationToken) =>
        RevokeOtherSessionsAsync(userId, keepTokenValue: null, timeProvider.GetUtcNow(), cancellationToken);

    /// <summary>
    /// Ends every session of <paramref name="userId"/> except the one <paramref name="keepTokenValue"/>
    /// belongs to (spec 0007, R-6); with no (known) token to keep, ends them all. Runs inside the
    /// caller's transaction.
    /// </summary>
    public async Task RevokeOtherSessionsAsync(Guid userId, string? keepTokenValue, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // Lock the user's active tokens first: a rotation already in flight finishes before we go on,
        // and the UPDATE below — a new statement, so a new snapshot — then also sees its successor.
        // A rotation that starts later waits for this transaction and finds its token revoked.
        await db.RefreshTokens
            .FromSql($"SELECT * FROM identity.refresh_token WHERE user_id = {userId} AND revoked_at IS NULL FOR UPDATE")
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        // The family is kept when the presented token is still active, or was rotated within
        // RotationGrace — another tab refreshed while this request was on its way. An older rotated
        // token is a reuse signal: its successor may be in someone else's hands, so every session
        // ends, this one included (review round 2, F2-1).
        Guid? keepFamily = null;
        if (!string.IsNullOrEmpty(keepTokenValue))
        {
            var hash = TokenService.Hash(keepTokenValue);
            var graceStart = now - RotationGrace;
            keepFamily = await db.RefreshTokens
                .AsNoTracking()
                .Where(t => t.UserId == userId && t.TokenHash == hash)
                .Where(t => t.RevokedAt == null || (t.ReplacedById != null && t.RevokedAt >= graceStart))
                .Select(t => (Guid?)t.FamilyId)
                .SingleOrDefaultAsync(cancellationToken);
        }

        var others = db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null);
        if (keepFamily is { } family)
        {
            others = others.Where(t => t.FamilyId != family);
        }

        await others.ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAt, now), cancellationToken);
    }

    /// <summary>
    /// Spec 0027, R-1 / R-2: deletes every row of the sessions that ended more than <see cref="EndedRetention"/>
    /// before <paramref name="now"/>, rotated, revoked or never used. A session's rows all carry its end
    /// (<see cref="RefreshToken.Rotate"/>), so a session goes as a whole; live sessions keep every row, which reuse
    /// detection and the rotation grace read. Returns how many rows went.
    /// </summary>
    public Task<int> DeleteEndedAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var endedBefore = now - EndedRetention;
        return db.RefreshTokens.Where(t => t.ExpiresAt < endedBefore).ExecuteDeleteAsync(cancellationToken);
    }

    // Row lock: two concurrent rotations of one token are serialised, so at most one succeeds.
    // Parameterised raw SQL (docs/security.md, Input & output): EF Core has no FOR UPDATE operator.
    private Task<RefreshToken?> FindForUpdateAsync(string value, CancellationToken cancellationToken)
    {
        var hash = TokenService.Hash(value);
        return db.RefreshTokens
            .FromSql($"SELECT * FROM identity.refresh_token WHERE token_hash = {hash} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
    }

    private async Task RevokeFamilyAsync(Guid familyId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var active = await db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var member in active)
        {
            member.Revoke(now);
        }
    }
}
