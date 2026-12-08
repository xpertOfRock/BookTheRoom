using Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.EntityConfigurations
{
    public class ServiceConfiguration : IEntityTypeConfiguration<Service>
    {
        public void Configure(EntityTypeBuilder<Service> builder)
        {
            builder.ToTable("Services");
            builder.HasKey(x => x.Id);

            // As text: readable in the database and safe if the enum is reordered.
            builder
                .Property(x => x.Type)
                .HasConversion<string>()
                .HasMaxLength(30)
                .IsRequired();

            builder
                .Property(x => x.Description)
                .HasMaxLength(150);

            builder
                .Property(x => x.Price)
                .IsRequired()
                .HasColumnType("decimal(18,2)");

            // Also serves the filter "hotels that offer X".
            builder
                .HasIndex(x => new { x.HotelId, x.Type })
                .IsUnique();

            builder.ToTable(t => t.HasCheckConstraint("CK_Services_Price", "\"Price\" >= 0"));
        }
    }
}
