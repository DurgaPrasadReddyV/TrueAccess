using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TrueAccess;

public class GraphEdgeConfiguration : IEntityTypeConfiguration<GraphEdge>
{
    public void Configure(EntityTypeBuilder<GraphEdge> builder)
    {
        builder.ToTable("Edges");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.EdgeType).IsRequired().HasMaxLength(100);

        builder.Property(e => e.Properties)
            .HasConversion(new JsonDictionaryConverter())
            .HasColumnType("nvarchar(max)"); // On Postgres: HasColumnType("jsonb")

        builder.Property(e => e.ConfidenceLevel).HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.IngestionMethod).HasConversion<string>().HasMaxLength(40);

        builder.HasOne(e => e.Namespace)
            .WithMany(ns => ns.Edges)
            .HasForeignKey(e => e.NamespaceId)
            .OnDelete(DeleteBehavior.Restrict);

        // Two FKs into the same Nodes table — Restrict avoids SQL Server's
        // multiple-cascade-path error and matches "edges are never deleted" anyway.
        builder.HasOne(e => e.SourceNode)
            .WithMany(n => n.OutgoingEdges)
            .HasForeignKey(e => e.SourceNodeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.TargetNode)
            .WithMany(n => n.IncomingEdges)
            .HasForeignKey(e => e.TargetNodeId)
            .OnDelete(DeleteBehavior.Restrict);

        // Blast-radius / lineage traversal: "edges out of/into node X, active at time T".
        builder.HasIndex(e => new { e.SourceNodeId, e.EdgeType, e.ValidFrom, e.ValidTo });
        builder.HasIndex(e => new { e.TargetNodeId, e.EdgeType, e.ValidFrom, e.ValidTo });
        builder.HasIndex(e => e.EdgeType);

        // Lets a blast-radius query flag "this path exists, but only at Low/Medium confidence".
        builder.HasIndex(e => e.ConfidenceLevel);
    }
}
