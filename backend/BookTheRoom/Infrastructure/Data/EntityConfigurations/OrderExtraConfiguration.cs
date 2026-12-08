using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.EntityConfigurations
{
    public class OrderExtraConfiguration : IEntityTypeConfiguration<OrderExtra>
    {
        public void Configure(EntityTypeBuilder<OrderExtra> builder)
        {
            builder.ToTable("OrderExtras", t => t.HasCheckConstraint("CK_OrderExtras_Price", "\"Price\" >= 0"));
            builder.HasKey(e => e.Id);

            builder.Property(e => e.Type)
                .HasConversion<string>()
                .HasMaxLength(30)
                .IsRequired();

            builder.Property(e => e.Price)
                .HasColumnType("decimal(18,2)");

            // An order has each extra at most once.
            builder.HasIndex(e => new { e.OrderId, e.Type }).IsUnique();
        }
    }
}
