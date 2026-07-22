using Microsoft.EntityFrameworkCore;
namespace TrueAccess;

public class TrueAccessDbContext : DbContext
{
    public TrueAccessDbContext(DbContextOptions<TrueAccessDbContext> options) : base(options)
    {
    }

    public DbSet<NamespaceAuthority> Namespaces => Set<NamespaceAuthority>();
    public DbSet<GraphNode> Nodes => Set<GraphNode>();
    public DbSet<GraphEdge> Edges => Set<GraphEdge>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TrueAccessDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
