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

    public class PartnerStatusConfiguration : IEntityTypeConfiguration<PartnerStatus>
    {
        public void Configure(EntityTypeBuilder<PartnerStatus> builder)
        {
            builder.HasKey(s => s.PartnerName);
            builder.Property(s => s.PartnerName).HasMaxLength(50);
        }
    }
}
