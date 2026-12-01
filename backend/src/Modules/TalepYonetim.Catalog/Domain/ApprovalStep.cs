namespace TalepYonetim.Catalog.Domain;

/// <summary>One step of an approval workflow and the rule that resolves its approver (docs/domain.md: Onay Adımı).</summary>
public sealed class ApprovalStep(Guid id, Guid workflowId, int order, string approverRule)
{
    public Guid Id { get; private set; } = id;

    public Guid WorkflowId { get; private set; } = workflowId;

    /// <summary>1-based position in the workflow.</summary>
    public int Order { get; private set; } = order;

    public string ApproverRule { get; private set; } = approverRule;
}
