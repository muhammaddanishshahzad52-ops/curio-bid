using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;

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
        public string Category { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal StartingPrice { get; set; }
        public string EvidenceType { get; set; } = string.Empty;
        public string VideoUrl { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }

        public ListingStatus Status { get; set; } = ListingStatus.Pending;

        public string SellerId { get; set; } = string.Empty;
        public ApplicationUser? Seller { get; set; }

        public string ReviewerId { get; set; } = string.Empty;
        public ApplicationUser? Reviewer { get; set; }

        public string? ReviewerNote { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ReviewedAt { get; set; }
        public DateTime? AuctionEndsAt { get; set; }   // UTC, set on approval

        // ---- bidding ----
        public decimal CurrentBid { get; set; }          // 0 until the first bid
        public string? HighBidderId { get; set; }
        public ApplicationUser? HighBidder { get; set; }
        public ICollection<Bid> Bids { get; set; } = new List<Bid>();

        // SQL Server changes this value on every update. We use it to detect two
        // people saving the same row at the same moment.
        [Timestamp]
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    }
}