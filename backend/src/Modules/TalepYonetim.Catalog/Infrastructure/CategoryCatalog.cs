using Microsoft.EntityFrameworkCore;
using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Catalog.Domain;

namespace TalepYonetim.Catalog.Infrastructure;

internal sealed class CategoryCatalog(CatalogDbContext db) : ICategoryCatalog
{
    public async Task<CategoryInfo?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        (await Project(db.Categories.Where(c => c.Id == id)).ToListAsync(cancellationToken)).SingleOrDefault();

    public async Task<IReadOnlyList<CategoryInfo>> ListAsync(CancellationToken cancellationToken) =>
        await Project(db.Categories.OrderBy(c => c.ItUnit).ThenBy(c => c.SortOrder)).ToListAsync(cancellationToken);

    private IQueryable<CategoryInfo> Project(IQueryable<RequestCategory> categories) =>
        categories.AsNoTracking().Select(category => new CategoryInfo(
            category.Id,
            category.Name,
            category.ItUnit,
            db.Steps.Count(s => s.WorkflowId == category.WorkflowId)));
}
