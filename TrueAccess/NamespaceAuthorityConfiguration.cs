using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TrueAccess;

public class NamespaceAuthorityConfiguration : IEntityTypeConfiguration<NamespaceAuthority>
{
    public void Configure(EntityTypeBuilder<NamespaceAuthority> builder)
    {
        builder.ToTable("Namespaces");
        builder.HasKey(n => n.Id);

        builder.Property(n => n.Key).IsRequired().HasMaxLength(200);
        builder.HasIndex(n => n.Key).IsUnique();

        builder.Property(n => n.DisplayName).IsRequired().HasMaxLength(200);
        builder.Property(n => n.SourceSystemType).HasMaxLength(100);

        builder.Property(n => n.DefaultConfidenceLevel).HasConversion<string>().HasMaxLength(20);
        builder.Property(n => n.DefaultIngestionMethod).HasConversion<string>().HasMaxLength(40);

        builder.ToTable(t => t.HasCheckConstraint("CK_Namespaces_TrustScore_Range", "TrustScore >= 0 AND TrustScore <= 100"));
    }
}
