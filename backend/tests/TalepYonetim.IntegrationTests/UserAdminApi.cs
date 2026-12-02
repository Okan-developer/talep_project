using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TalepYonetim.Identity.Infrastructure;

namespace TalepYonetim.IntegrationTests;

/// <summary>HTTP and database helpers for the spec 0005 user-administration tests.</summary>
public static class UserAdminApi
{
    public const string UsersPath = "/api/admin/users";
    public const string RefreshPath = "/api/auth/refresh";

    /// <summary>Sets a user's active flag straight in the database: a precondition, not the behavior under test.</summary>
    public static async Task SetActiveDirectlyAsync(AuthTestHost host, Guid userId, bool isActive)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByIdAsync(userId.ToString());
        user.ShouldNotBeNull();
        user.IsActive = isActive;
        (await users.UpdateAsync(user)).Succeeded.ShouldBeTrue();
    }
}
