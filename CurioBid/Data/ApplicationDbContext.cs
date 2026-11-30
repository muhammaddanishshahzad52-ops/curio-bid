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
        public DbSet<Category> Categories => Set<Category>();
        public DbSet<ReviewerCategory> ReviewerCategories => Set<ReviewerCategory>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);   // required: sets up the Identity tables

            builder.Entity<Category>(e =>
            {
                e.Property(c => c.Name).HasMaxLength(60).IsRequired();
                e.HasIndex(c => c.Name).IsUnique();
            });

            builder.Entity<ReviewerCategory>(e =>
            {
                e.HasKey(rc => new { rc.CategoryId, rc.ReviewerId });

                e.HasOne(rc => rc.Category).WithMany(c => c.ReviewerLinks)
                    .HasForeignKey(rc => rc.CategoryId)
                    .OnDelete(DeleteBehavior.Cascade);

                // Deleting a reviewer account removes their category links
                e.HasOne(rc => rc.Reviewer).WithMany()
                    .HasForeignKey(rc => rc.ReviewerId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<Listing>(e =>
            {
                e.Property(l => l.StartingPrice).HasPrecision(18, 2);
                e.Property(l => l.CurrentBid).HasPrecision(18, 2);
                e.Property(l => l.Status).HasConversion<string>().HasMaxLength(20);

                // A category with listings can't be deleted (hide it instead)
                e.HasOne(l => l.Category).WithMany(c => c.Listings)
                    .HasForeignKey(l => l.CategoryId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(l => l.Seller).WithMany()
                    .HasForeignKey(l => l.SellerId)
                    .OnDelete(DeleteBehavior.Restrict);

                // If a reviewer account is deleted, old listings keep existing with ReviewerId = null
                e.HasOne(l => l.Reviewer).WithMany()
                    .HasForeignKey(l => l.ReviewerId)
                    .OnDelete(DeleteBehavior.SetNull);

                e.HasOne(l => l.HighBidder).WithMany()
                    .HasForeignKey(l => l.HighBidderId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasIndex(l => new { l.ReviewerId, l.Status });
                e.HasIndex(l => new { l.Status, l.AuctionEndsAt });
            });

            builder.Entity<Bid>(e =>
            {
                e.Property(b => b.Amount).HasPrecision(18, 2);

                e.HasOne(b => b.Listing).WithMany(l => l.Bids)
                    .HasForeignKey(b => b.ListingId)
                    .OnDelete(DeleteBehavior.Cascade);

                e.HasOne(b => b.Bidder).WithMany()
                    .HasForeignKey(b => b.BidderId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasIndex(b => new { b.ListingId, b.Amount });
            });
        }
    }
}