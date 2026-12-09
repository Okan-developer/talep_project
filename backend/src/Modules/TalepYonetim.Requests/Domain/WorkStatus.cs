namespace TalepYonetim.Requests.Domain;

/// <summary>Why <see cref="Request.ChangeWorkStatus"/> refused (spec 0011, R-4).</summary>
public enum WorkStatusRefusal
{
    /// <summary>
    /// The only moves are Atandı → İşlemde and İşlemde → Tamamlandı (BR-2): any other target from the current status,
    /// the same status included.
    /// </summary>
    TransitionNotAllowed,
}
