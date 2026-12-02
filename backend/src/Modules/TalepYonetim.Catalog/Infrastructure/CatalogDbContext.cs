using Microsoft.EntityFrameworkCore;
using TalepYonetim.Catalog.Domain;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Catalog.Infrastructure;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public const string Schema = "catalog";

    public DbSet<RequestCategory> Categories => Set<RequestCategory>();

    public DbSet<ApprovalWorkflow> Workflows => Set<ApprovalWorkflow>();

    public DbSet<ApprovalStep> Steps => Set<ApprovalStep>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<ApprovalWorkflow>(workflow =>
        {
            workflow.ToTable("approval_workflow");
            workflow.HasKey(w => w.Id);
            workflow.Property(w => w.Id).ValueGeneratedNever();
            workflow.Property(w => w.Name).HasMaxLength(100).IsRequired();
            workflow.HasData(SeedCategories.Direct);
        });

        modelBuilder.Entity<ApprovalStep>(step =>
        {
            step.ToTable("approval_step");
            step.HasKey(s => s.Id);
            step.Property(s => s.Id).ValueGeneratedNever();
            step.Property(s => s.ApproverRule).HasMaxLength(200).IsRequired();
            step.HasIndex(s => new { s.WorkflowId, s.Order }).IsUnique();
            step.HasOne<ApprovalWorkflow>().WithMany().HasForeignKey(s => s.WorkflowId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RequestCategory>(category =>
        {
            category.ToTable("request_category");
            category.HasKey(c => c.Id);
            category.Property(c => c.Id).ValueGeneratedNever();
            category.Property(c => c.Name).HasMaxLength(100).IsRequired();
            category.Property(c => c.ItUnit).HasConversion<string>().HasMaxLength(20); // enums as strings
            category.HasIndex(c => new { c.ItUnit, c.Name }).IsUnique();
            category.HasOne<ApprovalWorkflow>().WithMany().HasForeignKey(c => c.WorkflowId).OnDelete(DeleteBehavior.Restrict);
            category.HasData(SeedCategories.All);
        });

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(SnakeCase.From(property.Name));
            }
        }
    }
}
