using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Notifications.Application;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Notifications.Endpoints;

/// <summary>
/// Spec 0015. Every signed-in user reads and marks their own notifications (R-4…R-8): no permission beyond the
/// fallback policy, and every query is of the signed-in user's notifications only.
/// </summary>
public static class NotificationEndpoints
{
    public const string NotFoundCode = "notification_not_found";
    public const string NotFoundTitle = "Bildirim bulunamadı";
    public const string NotFoundDetail = "Bildirim bulunamadı.";
    public const string InvalidPage = "Sayfa numarası 1 ya da daha büyük olmalıdır.";
    public static readonly string InvalidPageSize = $"Sayfa boyutu 1 ile {NotificationQueries.MaxPageSize} arasında olmalıdır.";

    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        var notifications = app.MapGroup("/api/notifications").WithTags("Notifications");

        notifications.MapGet("/", ListAsync).WithName("GetNotifications");
        notifications.MapGet("/unread-count", UnreadCountAsync).WithName("GetUnreadNotificationCount");
        notifications.MapPost("/{id:guid}/read", MarkReadAsync).WithName("MarkNotificationRead");
        notifications.MapPost("/read-all", MarkAllReadAsync).WithName("MarkAllNotificationsRead");
        return app;
    }

    /// <summary>R-6 / R-7: one page of the user's notifications, newest first; the panel asks for 10, the page for 20.</summary>
    private static async Task<Results<Ok<NotificationPageView>, ValidationProblem>> ListAsync(
        NotificationQueries query, ClaimsPrincipal principal, CancellationToken cancellationToken, int? page = null, int? pageSize = null)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var requestedPage = page ?? 1;
        var requestedSize = pageSize ?? NotificationQueries.MaxPageSize;
        if (requestedPage < 1)
        {
            errors["page"] = [InvalidPage];
        }

        if (requestedSize is < 1 or > NotificationQueries.MaxPageSize)
        {
            errors["pageSize"] = [InvalidPageSize];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(
                errors,
                title: ValidationMessages.Title,
                detail: ValidationMessages.Detail,
                extensions: new Dictionary<string, object?> { [ProblemExtensions.Code] = "validation_failed" });
        }

        return TypedResults.Ok(await query.ListAsync(RecipientOf(principal), requestedPage, requestedSize, cancellationToken));
    }

    private static async Task<Ok<UnreadCountView>> UnreadCountAsync(
        NotificationQueries query, ClaimsPrincipal principal, CancellationToken cancellationToken) =>
        TypedResults.Ok(await query.UnreadCountAsync(RecipientOf(principal), cancellationToken));

    /// <summary>R-8: 204 when the user's own; another user's and a missing one get the same 404 (R-4).</summary>
    private static async Task<Results<NoContent, ProblemHttpResult>> MarkReadAsync(
        Guid id, MarkReadHandlers handlers, ClaimsPrincipal principal, CancellationToken cancellationToken) =>
        await handlers.MarkAsync(RecipientOf(principal), id, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: NotFoundTitle,
                detail: NotFoundDetail,
                extensions: new Dictionary<string, object?> { [ProblemExtensions.Code] = NotFoundCode });

    private static async Task<NoContent> MarkAllReadAsync(
        MarkReadHandlers handlers, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        await handlers.MarkAllAsync(RecipientOf(principal), cancellationToken);
        return TypedResults.NoContent();
    }

    private static Guid RecipientOf(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(UserClaims.UserId)!);
}
