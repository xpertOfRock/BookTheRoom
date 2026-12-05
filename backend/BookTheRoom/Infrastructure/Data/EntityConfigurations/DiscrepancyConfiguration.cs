using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.EntityConfigurations
{
    public class DiscrepancyConfiguration : IEntityTypeConfiguration<Discrepancy>
    {
        public void Configure(EntityTypeBuilder<Discrepancy> builder)
        {
            builder.Property(d => d.Key).HasMaxLength(150);
            builder.Property(d => d.PartnerName).HasMaxLength(50);
            builder.Property(d => d.Description).HasMaxLength(500);
            builder.Property(d => d.SiteState).HasMaxLength(200);
            builder.Property(d => d.OtherState).HasMaxLength(200);
            builder.Property(d => d.LastActionBy).HasMaxLength(256);

            // One unresolved record per problem, even if two audits run at once. 2 = Resolved.
            builder.HasIndex(d => d.Key).IsUnique().HasFilter("\"Status\" <> 2");
            builder.HasIndex(d => d.ResolvedAt);
        }
    }

    public class DiscrepancyAnalysisConfiguration : IEntityTypeConfiguration<DiscrepancyAnalysis>
    {
        public void Configure(EntityTypeBuilder<DiscrepancyAnalysis> builder)
        {
            // Only the latest opinion is kept.
            builder.HasKey(a => a.DiscrepancyId);
            builder.HasOne<Discrepancy>().WithOne().HasForeignKey<DiscrepancyAnalysis>(a => a.DiscrepancyId).OnDelete(DeleteBehavior.Cascade);
            builder.Property(a => a.Model).HasMaxLength(100);
            builder.Property(a => a.Explanation).HasMaxLength(1000);
            builder.Property(a => a.Consequences).HasMaxLength(1000);
        }
    }

    public class AiUsageConfiguration : IEntityTypeConfiguration<AiUsage>
    {
        public void Configure(EntityTypeBuilder<AiUsage> builder)
        {
            builder.Property(u => u.Purpose).HasMaxLength(50);
            builder.Property(u => u.Model).HasMaxLength(100);
            builder.Property(u => u.CostUsd).HasPrecision(12, 6);
            builder.HasIndex(u => u.CreatedAt);
        }
    }

    public class PartnerStatusConfiguration : IEntityTypeConfiguration<PartnerStatus>
    {
        public void Configure(EntityTypeBuilder<PartnerStatus> builder)
        {
            builder.HasKey(s => s.PartnerName);
            builder.Property(s => s.PartnerName).HasMaxLength(50);
        }
    }
}
