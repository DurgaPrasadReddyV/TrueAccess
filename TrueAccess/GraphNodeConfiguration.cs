using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TrueAccess;

public class GraphNodeConfiguration : IEntityTypeConfiguration<GraphNode>
{
    public void Configure(EntityTypeBuilder<GraphNode> builder)
    {
        builder.ToTable("Nodes");
        builder.HasKey(n => n.Id);

        builder.Property(n => n.ExternalId).IsRequired().HasMaxLength(500);
        builder.Property(n => n.ResourceType).IsRequired().HasMaxLength(100);
        builder.Property(n => n.DisplayName).HasMaxLength(400);

        builder.Property(n => n.Properties)
            .HasConversion(new JsonDictionaryConverter())
            .HasColumnType("nvarchar(max)"); // On Postgres: HasColumnType("jsonb")

        // Store enums as their string names, not ints — readable in the DB
        // and safe to reorder/insert new values without renumbering rows.
        builder.Property(n => n.Role).HasConversion<string>().HasMaxLength(20);
        builder.Property(n => n.ConfidenceLevel).HasConversion<string>().HasMaxLength(20);
        builder.Property(n => n.IngestionMethod).HasConversion<string>().HasMaxLength(40);

        builder.ToTable(t => t.HasCheckConstraint("CK_Nodes_TrustScore_Range", "TrustScore >= 0 AND TrustScore <= 100"));

        builder.HasOne(n => n.Namespace)
            .WithMany(ns => ns.Nodes)
            .HasForeignKey(n => n.NamespaceId)
            .OnDelete(DeleteBehavior.Restrict);

        // A given external resource can appear multiple times as its state
        // changes over time — each version gets its own ValidFrom.
        builder.HasIndex(n => new { n.NamespaceId, n.ExternalId, n.ValidFrom }).IsUnique();

        // Supports "what did the graph look like at time T" point-in-time queries.
        builder.HasIndex(n => new { n.ValidFrom, n.ValidTo });
        builder.HasIndex(n => n.ResourceType);

        // Supports the agent-analysis backlog ("find every opaque node") and
        // low-trust triage ("show me everything below a trust threshold").
        builder.HasIndex(n => n.IsOpaque);
        builder.HasIndex(n => n.TrustScore);
    }
}
