using CurioBid.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Listing> Listings => Set<Listing>();
        public DbSet<Bid> Bids => Set<Bid>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);   // required: sets up the Identity tables

            builder.Entity<Listing>(e =>
            {
                e.Property(l => l.StartingPrice).HasPrecision(18, 2);
                e.Property(l => l.CurrentBid).HasPrecision(18, 2);
                e.Property(l => l.Status).HasConversion<string>().HasMaxLength(20);

                e.HasOne(l => l.Seller).WithMany()
                    .HasForeignKey(l => l.SellerId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(l => l.Reviewer).WithMany()
                    .HasForeignKey(l => l.ReviewerId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(l => l.HighBidder).WithMany()
                    .HasForeignKey(l => l.HighBidderId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasIndex(l => new { l.ReviewerId, l.Status });
                e.HasIndex(l => new { l.Status, l.AuctionEndsAt });   // the home page query
            });

            builder.Entity<Bid>(e =>
            {
                e.Property(b => b.Amount).HasPrecision(18, 2);

                // Deleting a listing deletes its bids
                e.HasOne(b => b.Listing).WithMany(l => l.Bids)
                    .HasForeignKey(b => b.ListingId)
                    .OnDelete(DeleteBehavior.Cascade);

                // A user with bids on record can't be silently deleted
                e.HasOne(b => b.Bidder).WithMany()
                    .HasForeignKey(b => b.BidderId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasIndex(b => new { b.ListingId, b.Amount });
            });
        }
    }
}