using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.EntityConfigurations
{
    public class ChatMessageConfiguration : IEntityTypeConfiguration<ChatMessage>
    {
        public void Configure(EntityTypeBuilder<ChatMessage> builder)
        {
            builder
                .ToTable("ChatMessages");           

            builder
                .HasKey(x => x.Id);

            builder
                .Property(x => x.UserName)
                .HasMaxLength(100);

            builder
                .Property(x => x.Message)
                .HasMaxLength(2000);

            builder
                .HasMany(x => x.Attachments)
                .WithOne()
                .HasForeignKey(a => a.MessageId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class ChatAttachmentConfiguration : IEntityTypeConfiguration<ChatAttachment>
    {
        public void Configure(EntityTypeBuilder<ChatAttachment> builder)
        {
            builder.ToTable("ChatAttachments");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.FileName).HasMaxLength(255);
            builder.Property(x => x.ContentType).HasMaxLength(100);
        }
    }

    public class ChatAttachmentContentConfiguration : IEntityTypeConfiguration<ChatAttachmentContent>
    {
        public void Configure(EntityTypeBuilder<ChatAttachmentContent> builder)
        {
            builder.ToTable("ChatAttachmentContents");
            builder.HasKey(x => x.AttachmentId);

            // No navigation either way: the bytes are never loaded together with the chat.
            builder
                .HasOne<ChatAttachment>()
                .WithOne()
                .HasForeignKey<ChatAttachmentContent>(x => x.AttachmentId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
