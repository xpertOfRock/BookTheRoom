using Infrastructure.Data.EntityConfigurations;
using Infrastructure.Identity;
using Shared.Messaging.RabbitMq;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;


namespace Infrastructure
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

        public DbSet<Chat> Chats { get; set; }
        public DbSet<ChatMessage> Messages { get; set; }
        public DbSet<ChatAttachment> ChatAttachments { get; set; }
        public DbSet<ChatAttachmentContent> ChatAttachmentContents { get; set; }
        public DbSet<Hotel> Hotels { get; set; }
        public DbSet<Room> Rooms { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderExtra> OrderExtras { get; set; }
        public DbSet<Comment> Comments { get; set; }
        public DbSet<Apartment> Apartments { get; set; }
        public DbSet<Service> Services { get; set; }
        public DbSet<Discrepancy> Discrepancies { get; set; }
        public DbSet<PartnerStatus> PartnerStatuses { get; set; }
        public DbSet<DiscrepancyAnalysis> DiscrepancyAnalyses { get; set; }
        public DbSet<AiUsage> AiUsages { get; set; }
        public DbSet<OutboxMessage> OutboxMessages { get; set; }
        public DbSet<InboxMessage> InboxMessages { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.ApplyConfiguration(new ApartmentConfiguration());
            modelBuilder.ApplyConfiguration(new ChatConfiguration());
            modelBuilder.ApplyConfiguration(new ChatMessageConfiguration());
            modelBuilder.ApplyConfiguration(new ChatAttachmentConfiguration());
            modelBuilder.ApplyConfiguration(new ChatAttachmentContentConfiguration());
            modelBuilder.ApplyConfiguration(new CommentConfiguration());
            modelBuilder.ApplyConfiguration(new HotelConfiguration());
            modelBuilder.ApplyConfiguration(new OrderConfiguration());
            modelBuilder.ApplyConfiguration(new OrderExtraConfiguration());
            modelBuilder.ApplyConfiguration(new DiscrepancyConfiguration());
            modelBuilder.ApplyConfiguration(new PartnerStatusConfiguration());
            modelBuilder.ApplyConfiguration(new DiscrepancyAnalysisConfiguration());
            modelBuilder.ApplyConfiguration(new AiUsageConfiguration());
            modelBuilder.AddMessagingTables();
            modelBuilder.ApplyConfiguration(new RoomConfiguration());
            modelBuilder.ApplyConfiguration(new ServiceConfiguration());
        }
    }
}
