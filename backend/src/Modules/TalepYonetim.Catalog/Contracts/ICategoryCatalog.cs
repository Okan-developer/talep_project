namespace TalepYonetim.Catalog.Contracts;

/// <summary>A request category as other modules see it.</summary>
/// <param name="ApprovalStepCount">Steps in the category's approval workflow; 0 = straight to the unit.</param>
public sealed record CategoryInfo(Guid Id, string Name, ItUnit ItUnit, int ApprovalStepCount);

/// <summary>The Catalog module's public read surface.</summary>
public interface ICategoryCatalog
{
    /// <summary>The category, or <c>null</c> when there is none with this id.</summary>
    Task<CategoryInfo?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Every category, by unit and then in its defined order.</summary>
    Task<IReadOnlyList<CategoryInfo>> ListAsync(CancellationToken cancellationToken);
}
