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
        public DbSet<Notification> Notifications => Set<Notification>();
        public DbSet<Conversation> Conversations => Set<Conversation>();
        public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
        public DbSet<ListingMedia> MediaFiles => Set<ListingMedia>();
        public DbSet<Wallet> Wallets => Set<Wallet>();
        public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();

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

                e.HasOne(rc => rc.Reviewer).WithMany()
                    .HasForeignKey(rc => rc.ReviewerId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<Listing>(e =>
            {
                e.Property(l => l.StartingPrice).HasPrecision(18, 2);
                e.Property(l => l.CurrentBid).HasPrecision(18, 2);
                e.Property(l => l.Status).HasConversion<string>().HasMaxLength(20);

                e.HasOne(l => l.Category).WithMany(c => c.Listings)
                    .HasForeignKey(l => l.CategoryId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(l => l.Seller).WithMany()
                    .HasForeignKey(l => l.SellerId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(l => l.Reviewer).WithMany()
                    .HasForeignKey(l => l.ReviewerId)
                    .OnDelete(DeleteBehavior.SetNull);

                e.HasOne(l => l.HighBidder).WithMany()
                    .HasForeignKey(l => l.HighBidderId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasIndex(l => new { l.ReviewerId, l.Status });
                e.HasIndex(l => new { l.Status, l.IsClosed, l.AuctionEndsAt });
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

            builder.Entity<Notification>(e =>
            {
                e.Property(n => n.Type).HasConversion<string>().HasMaxLength(30);
                e.Property(n => n.Title).HasMaxLength(150).IsRequired();
                e.Property(n => n.Message).HasMaxLength(500).IsRequired();
                e.Property(n => n.LinkUrl).HasMaxLength(200);

                e.HasOne(n => n.User).WithMany()
                    .HasForeignKey(n => n.UserId)
                    .OnDelete(DeleteBehavior.Cascade);

                e.HasIndex(n => new { n.UserId, n.IsRead, n.CreatedAt });
            });

            builder.Entity<Conversation>(e =>
            {
                e.HasIndex(c => c.ListingId).IsUnique();   // one chat per auction

                e.HasOne(c => c.Listing).WithMany()
                    .HasForeignKey(c => c.ListingId)
                    .OnDelete(DeleteBehavior.Cascade);

                e.HasOne(c => c.Seller).WithMany()
                    .HasForeignKey(c => c.SellerId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(c => c.Buyer).WithMany()
                    .HasForeignKey(c => c.BuyerId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<ChatMessage>(e =>
            {
                e.Property(m => m.Text).HasMaxLength(1000).IsRequired();

                e.HasOne(m => m.Conversation).WithMany(c => c.Messages)
                    .HasForeignKey(m => m.ConversationId)
                    .OnDelete(DeleteBehavior.Cascade);

                e.HasOne(m => m.Sender).WithMany()
                    .HasForeignKey(m => m.SenderId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasIndex(m => new { m.ConversationId, m.SentAt });
            });
            //Media
            builder.Entity<ListingMedia>(e =>
            {
                e.Property(m => m.Id).ValueGeneratedNever();   // we create the GUID ourselves
                e.Property(m => m.Kind).HasConversion<string>().HasMaxLength(10);
                e.Property(m => m.StoredName).HasMaxLength(80).IsRequired();
                e.Property(m => m.OriginalName).HasMaxLength(150);
                e.Property(m => m.ContentType).HasMaxLength(50).IsRequired();

                e.HasOne(m => m.Listing).WithMany(l => l.Media)
                    .HasForeignKey(m => m.ListingId)
                    .OnDelete(DeleteBehavior.Cascade);

                e.HasIndex(m => m.ListingId);
            });

            //Wallet + ledger
            builder.Entity<Wallet>(e =>
            {
                e.Property(w => w.Balance).HasPrecision(18, 2);
                e.Property(w => w.ActiveHolds).HasPrecision(18, 2);
                e.Property(w => w.RowVersion).IsRowVersion();   // concurrency token

                e.HasIndex(w => w.UserId).IsUnique();   // one wallet per account

                e.HasOne(w => w.User).WithMany()
                    .HasForeignKey(w => w.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<WalletTransaction>(e =>
            {
                e.Property(t => t.Type).HasConversion<string>().HasMaxLength(20);
                e.Property(t => t.Amount).HasPrecision(18, 2);
                e.Property(t => t.BalanceAfter).HasPrecision(18, 2);
                e.Property(t => t.HoldsAfter).HasPrecision(18, 2);
                e.Property(t => t.Note).HasMaxLength(300);

                e.HasOne(t => t.Wallet).WithMany(w => w.Transactions)
                    .HasForeignKey(t => t.WalletId)
                    .OnDelete(DeleteBehavior.Cascade);

                e.HasIndex(t => new { t.WalletId, t.CreatedAt });
            });
        }
    }
}