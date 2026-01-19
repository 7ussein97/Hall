using HallBooking.Models;
using Microsoft.EntityFrameworkCore;

namespace HallBooking.Context
{
   
    public class HallContext : DbContext
    {
        public HallContext(DbContextOptions<HallContext> options) : base(options) { }
        public DbSet<User> Users { get; set; }
        public DbSet<Hall> Halls { get; set; }
        public DbSet<HallImage> HallImages { get; set; }
        public DbSet<Booking> Bookings { get; set; }
        public DbSet<Payment> Payments { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            
            modelBuilder.Entity<Hall>()
                .HasOne(h => h.Owner)
                .WithMany(u => u.Halls)
                .HasForeignKey(h => h.OwnerId)
                .OnDelete(DeleteBehavior.Restrict); 

            modelBuilder.Entity<Booking>()
                .HasOne(b => b.Hall)
                .WithMany(h => h.Bookings)
                .HasForeignKey(b => b.HallId)
                .OnDelete(DeleteBehavior.Cascade); 

            modelBuilder.Entity<Booking>()
                .HasOne(b => b.Customer)
                .WithMany(u => u.Bookings)
                .HasForeignKey(b => b.CustomerId)
                .OnDelete(DeleteBehavior.Restrict); 

            modelBuilder.Entity<Payment>()
                .HasOne(p => p.Booking)
                .WithMany()
                .HasForeignKey(p => p.BookingId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<HallImage>()
                .HasOne(i => i.Hall)
                .WithMany(h => h.HallImages)
                .HasForeignKey(i => i.HallId)
                .OnDelete(DeleteBehavior.Cascade);
        }


    }
}
