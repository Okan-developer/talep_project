using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Identity.Infrastructure;

/// <summary>Marks an endpoint a user who must change their password may still call (spec 0006, R-6).</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Delegate)]
public sealed class AllowPendingPasswordChangeAttribute : Attribute;

/// <summary>
/// Spec 0006, R-6 (plan 0006, Risks 1–2): while the access token carries <see cref="TokenService.PasswordChangeClaim"/>,
/// every endpoint that needs a signed-in user is refused with 403 <c>password_change_required</c> unless it
/// carries <see cref="AllowPendingPasswordChangeAttribute"/>. Anonymous endpoints (login, refresh, logout, the
/// demo list) pass. One place covers every module. Runs after authorization, before the endpoint, so a
/// refused request changes nothing.
/// </summary>
public static class PasswordChangeGate
{
    public static readonly Error Required = new(
        "password_change_required", "Devam etmek için parolanızı değiştirmeniz gerekiyor.");

    public const string RequiredTitle = "Parola değişikliği gerekli";

    /// <summary>Adds the gate; the host calls it right after <c>UseAuthorization()</c>.</summary>
    public static IApplicationBuilder UsePasswordChangeGate(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (IsRefused(context))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                var problems = context.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problems.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context,
                    ProblemDetails =
                    {
                        Status = StatusCodes.Status403Forbidden,
                        Title = RequiredTitle,
                        Detail = Required.Message,
                        Extensions = { [ProblemExtensions.Code] = Required.Code },
                    },
                });
                return;
            }

            await next(context);
        });

    private static bool IsRefused(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated != true || !context.User.HasClaim(TokenService.PasswordChangeClaim, "true"))
        {
            return false;
        }

        var endpoint = context.GetEndpoint();
        return endpoint is not null
            && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null
            && endpoint.Metadata.GetMetadata<AllowPendingPasswordChangeAttribute>() is null;
    }
}
