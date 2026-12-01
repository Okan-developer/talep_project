using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Catalog.Domain;

namespace TalepYonetim.Catalog.Infrastructure;

/// <summary>The categories every environment starts with (spec 0004, R-1). Fixed ids keep the seed idempotent.</summary>
internal static class SeedCategories
{
    public static readonly ApprovalWorkflow Direct = new(Guid.Parse("019ad000-0000-7000-8000-000000000001"), "Doğrudan iletim");

    public static readonly RequestCategory[] All =
    [
        new(Guid.Parse("019ad000-0000-7000-8000-000000000101"), "Hata Bildirimi", ItUnit.Software, 1, Direct.Id),
        new(Guid.Parse("019ad000-0000-7000-8000-000000000102"), "Yeni Geliştirme", ItUnit.Software, 2, Direct.Id),
        new(Guid.Parse("019ad000-0000-7000-8000-000000000103"), "Değişiklik Talebi", ItUnit.Software, 3, Direct.Id),
        new(Guid.Parse("019ad000-0000-7000-8000-000000000201"), "Donanım", ItUnit.System, 1, Direct.Id),
        new(Guid.Parse("019ad000-0000-7000-8000-000000000202"), "Yetki/Erişim", ItUnit.System, 2, Direct.Id),
        new(Guid.Parse("019ad000-0000-7000-8000-000000000203"), "Sunucu", ItUnit.System, 3, Direct.Id),
        new(Guid.Parse("019ad000-0000-7000-8000-000000000204"), "Ağ", ItUnit.System, 4, Direct.Id),
    ];
}
