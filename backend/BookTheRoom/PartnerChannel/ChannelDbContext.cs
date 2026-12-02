using Microsoft.EntityFrameworkCore;
using Shared.Messaging.RabbitMq;

namespace PartnerChannel
{
    /// <summary>Copy of a room of BookTheRoom, refreshed by inventory snapshots.</summary>
    public class ChannelRoom
    {
        public int HotelId { get; set; }
        public int Number { get; set; }
        public string HotelName { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        // False when the room disappeared from the inventory; kept because reservations refer to it.
        public bool IsActive { get; set; }
    }

    /// <summary>
    /// Dates taken by a booking made outside this channel. Released blocks are kept, so that an older
    /// "reserved" event or snapshot arriving late can't occupy the room again.
    /// </summary>
    public class RoomBlock
    {
        public int OrderId { get; set; }
        public int HotelId { get; set; }
        public int RoomNumber { get; set; }
        public DateOnly CheckIn { get; set; }
        public DateOnly CheckOut { get; set; }
        public bool IsReleased { get; set; }
        public long Sequence { get; set; }
    }

    // Stored as int: append new values at the end, never reorder.
    public enum ReservationStatus
    {
        // Sold here, waiting for BookTheRoom to accept or reject it.
        Pending,
        Confirmed,
        // The guest cancelled it, waiting for BookTheRoom to release the room.
        Cancelling,
        Cancelled,
        Rejected,
        Completed
    }

    public class Reservation
    {
        public Guid Id { get; set; }
        public int HotelId { get; set; }
        public int RoomNumber { get; set; }
        public string GuestName { get; set; } = string.Empty;
        public DateOnly CheckIn { get; set; }
        public DateOnly CheckOut { get; set; }
        public decimal Price { get; set; }
        public ReservationStatus Status { get; set; }
        public string? RejectionReason { get; set; }
        public int? OrderId { get; set; }
        public long Sequence { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset UpdatedAt { get; set; }

        // Must stay in sync with the WHERE clause of EX_Reservations_NoOverlap.
        public static readonly ReservationStatus[] HoldingRoom =
            { ReservationStatus.Pending, ReservationStatus.Confirmed, ReservationStatus.Cancelling };
    }

    /// <summary>Single row: which snapshot was applied last.</summary>
    public class SyncState
    {
        public int Id { get; set; }
        public long SnapshotSequence { get; set; }
        public DateTimeOffset? SyncedAt { get; set; }
    }

    public class ChannelDbContext(DbContextOptions<ChannelDbContext> options) : DbContext(options)
    {
        public DbSet<ChannelRoom> Rooms { get; set; }
        public DbSet<RoomBlock> Blocks { get; set; }
        public DbSet<Reservation> Reservations { get; set; }
        public DbSet<SyncState> SyncStates { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.AddMessagingTables();

            modelBuilder.Entity<ChannelRoom>(room =>
            {
                room.HasKey(r => new { r.HotelId, r.Number });
                room.Property(r => r.Price).HasPrecision(18, 2);
            });

            modelBuilder.Entity<RoomBlock>(block =>
            {
                block.HasKey(b => b.OrderId);
                // The key is the order number of BookTheRoom, not a local counter.
                block.Property(b => b.OrderId).ValueGeneratedNever();
                block.HasIndex(b => new { b.HotelId, b.RoomNumber });
            });

            modelBuilder.Entity<Reservation>(reservation =>
            {
                reservation.Property(r => r.Id).ValueGeneratedNever();
                reservation.Property(r => r.GuestName).HasMaxLength(100);
                reservation.Property(r => r.Price).HasPrecision(18, 2);
            });

            modelBuilder.Entity<SyncState>(state =>
            {
                state.Property(s => s.Id).ValueGeneratedNever();
                state.HasData(new SyncState { Id = 1 });
            });
        }
    }
}
