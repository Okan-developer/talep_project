using TalepYonetim.Identity.Domain;

namespace TalepYonetim.Identity.Infrastructure;

/// <summary>The six demo departments (spec 0001, R-2). Fixed ids keep the seed idempotent.</summary>
internal static class DemoDepartments
{
    /// <summary>"BT Yazılım": its managers run the IT Software unit (spec 0010, R-1; plan 0010, Risk 2).</summary>
    public static readonly Guid ItSoftwareId = Guid.Parse("019aa000-0000-7000-8000-000000000005");

    /// <summary>"BT Sistem": its managers run the IT System unit (spec 0010, R-1).</summary>
    public static readonly Guid ItSystemId = Guid.Parse("019aa000-0000-7000-8000-000000000006");

    public static readonly Department[] All =
    [
        new(Guid.Parse("019aa000-0000-7000-8000-000000000001"), "İnsan Kaynakları"),
        new(Guid.Parse("019aa000-0000-7000-8000-000000000002"), "Muhasebe"),
        new(Guid.Parse("019aa000-0000-7000-8000-000000000003"), "Finans"),
        new(Guid.Parse("019aa000-0000-7000-8000-000000000004"), "Operasyon"),
        new(ItSoftwareId, "BT Yazılım"),
        new(ItSystemId, "BT Sistem"),
    ];
}
