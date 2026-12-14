using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Identity.Contracts;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.Requests.Domain;
using TalepYonetim.Requests.Infrastructure;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Requests.Application;

/// <summary>Either the created request or the field errors that stopped it.</summary>
public sealed record CreateRequestOutcome(RequestDetailView? Created, IDictionary<string, string[]>? Errors);

/// <summary>Spec 0004, R-2…R-6: validate, number, create and record a request in one transaction.</summary>
public sealed class CreateRequestHandler(
    RequestsDbContext db,
    RequestNumberGenerator numbers,
    ICategoryCatalog categories,
    IUserDirectory users,
    IValidator<CreateRequestInput> validator,
    DomainEventPublisher events,
    ModuleTransaction moduleTransaction,
    TimeProvider timeProvider)
{
    public const string CategoryNotInUnit = "Kategori seçilen BT birimine ait değil.";

    public async Task<CreateRequestOutcome> HandleAsync(CreateRequestInput input, Actor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(actor);

        var validation = await validator.ValidateAsync(input, cancellationToken);
        if (!validation.IsValid)
        {
            return Fail(validation.Errors
                .GroupBy(e => FieldName(e.PropertyName))
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray(), StringComparer.Ordinal));
        }

        if (!ContractNames.TryParse<ItUnit>(input.ItUnit, out var unit) || !ContractNames.TryParse<Priority>(input.Priority, out var priority))
        {
            throw new InvalidOperationException("The validator lets only contract names through.");
        }

        var category = await categories.FindAsync(Guid.Parse(input.CategoryId!), cancellationToken);
        if (category is null || category.ApprovalStepCount != 0)
        {
            return Fail("categoryId", ValidationMessages.InvalidChoice);
        }

        if (category.ItUnit != unit)
        {
            return Fail("categoryId", CategoryNotInUnit);
        }

        var departmentId = await users.FindDepartmentIdAsync(actor.UserId, cancellationToken)
            ?? throw new InvalidOperationException("The signed-in user no longer exists.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        using (moduleTransaction.Begin(transaction.GetDbTransaction()))
        {
            var now = timeProvider.GetUtcNow();
            var number = await numbers.NextAsync(RequestNumber.YearOf(now), cancellationToken);
            var request = Request.Create(number, category, priority, input.Title!, input.Description!, actor, departmentId, now);
            db.Requests.Add(request);
            await db.SaveChangesAsync(cancellationToken);

            await events.PublishAsync(
                new RequestCreated(
                    request.Id,
                    request.Number,
                    actor.UserId,
                    ContractNames.Of(request.Status),
                    now,
                    request.Title,
                    request.RequesterId,
                    request.ItUnit),
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new CreateRequestOutcome(RequestDetailQuery.ToView(request, category.Name, null, actor), null);
        }
    }

    private static CreateRequestOutcome Fail(string field, string message) =>
        Fail(new Dictionary<string, string[]>(StringComparer.Ordinal) { [field] = [message] });

    private static CreateRequestOutcome Fail(IDictionary<string, string[]> errors) => new(null, errors);

    private static string FieldName(string propertyName) =>
        System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(propertyName);
}
