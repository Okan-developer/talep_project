using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Identity.Domain;
using TalepYonetim.Identity.Infrastructure;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Identity.Application;

/// <summary>
/// The created user and the initial password (spec 0006, R-5). This is the only place the password ever
/// appears: the create response, sent with <c>Cache-Control: no-store</c> (R-8).
/// </summary>
public sealed record CreatedUserView(Guid Id, string FullName, string Email, string InitialPassword);

/// <summary>The outcome of a create: the created user, field errors (with their code), or a business error.</summary>
public sealed record CreateUserOutcome(CreatedUserView? Created, IDictionary<string, string[]>? Errors, string? ErrorCode, Error? Failure)
{
    public static CreateUserOutcome Invalid(IDictionary<string, string[]> errors, string code = "validation_failed") =>
        new(null, errors, code, null);

    public static CreateUserOutcome Refused(Error error) => new(null, null, null, error);
}

/// <summary>
/// Spec 0006, R-1…R-5 / R-7: creates an active user with a generated initial password that must be
/// changed at first sign-in. One transaction holds the user-administration lock (so two creates of one
/// e-mail run one after the other — plan 0006, Risk 6), the actor check, the e-mail check, the user, the
/// roles and the audit entry; any failure rolls all of it back.
/// </summary>
public sealed class CreateUserHandler(
    IdentityDbContext db,
    UserManager<AppUser> users,
    IValidator<CreateUserInput> validator,
    DomainEventPublisher events,
    ModuleTransaction moduleTransaction,
    TimeProvider timeProvider)
{
    private const string EmailField = "email";

    public async Task<CreateUserOutcome> HandleAsync(CreateUserInput input, Guid actorId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var validation = await validator.ValidateAsync(input, cancellationToken);
        if (!validation.IsValid)
        {
            return CreateUserOutcome.Invalid(validation.Errors
                .GroupBy(e => System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName))
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray(), StringComparer.Ordinal));
        }

        var department = await db.Departments.AsNoTracking().SingleOrDefaultAsync(d => d.Id == Guid.Parse(input.DepartmentId!), cancellationToken);
        if (department is null)
        {
            return CreateUserOutcome.Invalid(new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                ["departmentId"] = [ValidationMessages.InvalidChoice],
            });
        }

        var fullName = input.FullName!.Trim();
        var email = input.Email!.Trim();
        var roles = Roles.InCanonicalOrder(input.Roles!.Select(r => r!)).ToArray();
        var initialPassword = InitialPasswordGenerator.Generate();
        var user = new AppUser
        {
            Id = Guid.CreateVersion7(timeProvider.GetUtcNow()),
            UserName = email, // as the seed does: login looks the user up by e-mail
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            DepartmentId = department.Id,
            IsActive = true,
            MustChangePassword = true,
        };

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        using (moduleTransaction.Begin(transaction.GetDbTransaction()))
        {
            await UserAdministrationLock.AcquireAsync(db, cancellationToken);
            if (!await UserAdministrationLock.IsActiveAdminAsync(db, actorId, cancellationToken))
            {
                return CreateUserOutcome.Refused(UserAdminErrors.NotAllowed);
            }

            // Normalised (upper-invariant) lookup: letter case does not make a new e-mail; deactivated users count.
            if (await users.FindByEmailAsync(email) is not null)
            {
                return EmailTaken();
            }

            var created = await users.CreateAsync(user, initialPassword);
            if (!created.Succeeded)
            {
                if (created.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
                {
                    return EmailTaken();
                }

                // The validator is stricter than Identity's options, so this is a programming error.
                throw new InvalidOperationException("Identity refused a user the validator accepted: " +
                    string.Join(", ", created.Errors.Select(e => e.Code)));
            }

            var roleIds = await db.Roles.AsNoTracking()
                .Where(r => roles.Contains(r.Name!))
                .ToDictionaryAsync(r => r.Name!, r => r.Id, StringComparer.Ordinal, cancellationToken);
            foreach (var role in roles)
            {
                db.UserRoles.Add(new AppUserRole { UserId = user.Id, RoleId = roleIds[role] });
            }

            await db.SaveChangesAsync(cancellationToken);
            var details = $"Ad soyad: {fullName}; E-posta: {email}; Departman: {department.Name}; Roller: {RoleNames.Describe(roles)}";
            await events.PublishAsync(new UserCreated(user.Id, actorId, details, timeProvider.GetUtcNow()), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return new CreateUserOutcome(new CreatedUserView(user.Id, fullName, email, initialPassword), null, null, null);
    }

    private static CreateUserOutcome EmailTaken() =>
        CreateUserOutcome.Invalid(
            new Dictionary<string, string[]>(StringComparer.Ordinal) { [EmailField] = [UserAdminErrors.EmailTaken.Message] },
            UserAdminErrors.EmailTaken.Code);
}
