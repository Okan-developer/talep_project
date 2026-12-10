using Microsoft.EntityFrameworkCore;
using TalepYonetim.Requests.Domain;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Requests.Infrastructure;

/// <summary>The last request number given out in a year (spec 0004, R-5; plan 0004, risk 2).</summary>
public sealed class RequestNumberCounter
{
    public int Year { get; set; }

    public int LastValue { get; set; }
}

public sealed class RequestsDbContext(DbContextOptions<RequestsDbContext> options) : DbContext(options)
{
    public const string Schema = "requests";
    private const string RowVersionColumn = "xmin";

    public DbSet<Request> Requests => Set<Request>();

    public DbSet<RequestHistoryEntry> History => Set<RequestHistoryEntry>();

    public DbSet<RequestComment> Comments => Set<RequestComment>();

    public DbSet<RequestNumberCounter> NumberCounters => Set<RequestNumberCounter>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Request>(request =>
        {
            request.ToTable("request");
            request.HasKey(r => r.Id);
            request.Property(r => r.Id).ValueGeneratedNever();
            request.Property(r => r.Number).HasMaxLength(20).IsRequired();
            request.HasIndex(r => r.Number).IsUnique(); // BR-13: never repeats
            // varchar(n) counts characters, as R-3 does
            request.Property(r => r.Title).HasMaxLength(200).IsRequired();
            request.Property(r => r.Description).HasMaxLength(4000).IsRequired();
            request.Property(r => r.ItUnit).HasConversion<string>().HasMaxLength(20);
            request.Property(r => r.Priority).HasConversion<string>().HasMaxLength(20);
            request.Property(r => r.Status).HasConversion<string>().HasMaxLength(30);
            request.HasIndex(r => new { r.RequesterId, r.CreatedAt });
            request.HasIndex(r => new { r.ItUnit, r.CreatedAt }); // spec 0010: Birim Talepleri
            request.HasIndex(r => new { r.AssigneeId, r.CreatedAt }); // spec 0011: Bana Atanan İşler
            // optimistic concurrency on PostgreSQL's xmin (docs/conventions.md, Data rules; spec 0010, R-7)
            request.Property(r => r.Version).HasColumnName(RowVersionColumn).IsRowVersion();
            request.HasMany(r => r.History).WithOne().HasForeignKey(h => h.RequestId).OnDelete(DeleteBehavior.Cascade);
            request.Navigation(r => r.History).HasField("_history").UsePropertyAccessMode(PropertyAccessMode.Field);
            request.HasMany(r => r.Comments).WithOne().HasForeignKey(c => c.RequestId).OnDelete(DeleteBehavior.Cascade);
            request.Navigation(r => r.Comments).HasField("_comments").UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        // spec 0012: comments, internal notes and resolution notes; their own table, so writing one leaves the
        // request's row and its version as they are (G1; plan 0012, Risk 2)
        modelBuilder.Entity<RequestComment>(comment =>
        {
            comment.ToTable("request_comment");
            comment.HasKey(c => c.Id);
            comment.Property(c => c.Id).ValueGeneratedNever();
            comment.Property(c => c.AuthorName).HasMaxLength(200).IsRequired();
            comment.Property(c => c.Kind).HasConversion<string>().HasMaxLength(30);
            comment.Property(c => c.Body).HasMaxLength(2000).IsRequired(); // varchar(n) counts characters, as R-2 does
            comment.HasIndex(c => new { c.RequestId, c.CreatedAt });
        });

        modelBuilder.Entity<RequestHistoryEntry>(entry =>
        {
            entry.ToTable("request_history");
            entry.HasKey(h => h.Id);
            entry.Property(h => h.Id).ValueGeneratedNever();
            entry.Property(h => h.ActorName).HasMaxLength(200).IsRequired();
            entry.Property(h => h.Kind).HasConversion<string>().HasMaxLength(30);
            entry.Property(h => h.Status).HasConversion<string>().HasMaxLength(30);
            entry.Property(h => h.AssigneeName).HasMaxLength(200);
            entry.Property(h => h.PreviousAssigneeName).HasMaxLength(200);
        });

        modelBuilder.Entity<RequestNumberCounter>(counter =>
        {
            counter.ToTable("request_number_counter");
            counter.HasKey(c => c.Year);
            counter.Property(c => c.Year).ValueGeneratedNever();
        });

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties().Where(p => p.GetColumnName() != RowVersionColumn))
            {
                property.SetColumnName(SnakeCase.From(property.Name));
            }
        }
    }
}
