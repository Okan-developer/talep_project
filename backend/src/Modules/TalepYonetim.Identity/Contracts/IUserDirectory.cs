namespace TalepYonetim.Identity.Contracts;

/// <summary>The Identity module's public read surface for users.</summary>
public interface IUserDirectory
{
    /// <summary>The user's department, or <c>null</c> when there is no such user.</summary>
    Task<Guid?> FindDepartmentIdAsync(Guid userId, CancellationToken cancellationToken);
}

/// <summary>Claim names of the access token that other modules read (spec 0002, R-6).</summary>
public static class UserClaims
{
    /// <summary>The user's id.</summary>
    public const string UserId = "sub";

    /// <summary>The user's full name.</summary>
    public const string FullName = "name";
}
