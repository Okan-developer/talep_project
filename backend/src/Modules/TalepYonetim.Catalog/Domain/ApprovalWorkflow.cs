namespace TalepYonetim.Catalog.Domain;

/// <summary>An ordered template of approval steps (docs/domain.md: Onay Akışı). No steps = straight to the unit.</summary>
public sealed class ApprovalWorkflow(Guid id, string name)
{
    public Guid Id { get; private set; } = id;

    public string Name { get; private set; } = name;
}
