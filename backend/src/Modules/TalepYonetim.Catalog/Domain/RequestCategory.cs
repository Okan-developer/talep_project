using TalepYonetim.Catalog.Contracts;

namespace TalepYonetim.Catalog.Domain;

/// <summary>A request sub-type of one IT unit, bound to an approval workflow (docs/domain.md: Kategori).</summary>
public sealed class RequestCategory(Guid id, string name, ItUnit itUnit, int sortOrder, Guid workflowId)
{
    public Guid Id { get; private set; } = id;

    public string Name { get; private set; } = name;

    public ItUnit ItUnit { get; private set; } = itUnit;

    /// <summary>Position within its unit's list.</summary>
    public int SortOrder { get; private set; } = sortOrder;

    public Guid WorkflowId { get; private set; } = workflowId;
}
