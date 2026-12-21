using System.ComponentModel.DataAnnotations;

namespace CurioBid.Models
{
    public enum ListingStatus
    {
        Pending,
        NeedsProof,
        Approved,
        Rejected
    }

    public class Listing
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;

        public int CategoryId { get; set; }
        public Category? Category { get; set; }

        public string Description { get; set; } = string.Empty;
        public decimal StartingPrice { get; set; }
        public string EvidenceType { get; set; } = string.Empty;
        public string VideoUrl { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }

        // How long bidding stays open once the reviewer approves (set by the seller)
        public int DurationHours { get; set; } = 24;

        public ListingStatus Status { get; set; } = ListingStatus.Pending;

        public string SellerId { get; set; } = string.Empty;
        public ApplicationUser? Seller { get; set; }

        // Assigned automatically. Becomes null if that reviewer account is deleted later.
        public string? ReviewerId { get; set; }
        public ApplicationUser? Reviewer { get; set; }

        public string? ReviewerNote { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ReviewedAt { get; set; }
        public DateTime? AuctionEndsAt { get; set; }   // UTC, set on approval

        // ---- bidding ----
        public decimal CurrentBid { get; set; }
        public string? HighBidderId { get; set; }
        public ApplicationUser? HighBidder { get; set; }
        public ICollection<Bid> Bids { get; set; } = new List<Bid>();

        [Timestamp]
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();
        public bool IsClosed { get; set; }
        public DateTime? ClosedAt { get; set; }

        //Media
        public ICollection<ListingMedia> Media { get; set; } = new List<ListingMedia>();
    }
}