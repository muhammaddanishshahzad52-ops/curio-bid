namespace CurioBid.Models
{
    public class BidRowViewModel
    {
        public decimal Amount { get; set; }
        public DateTime PlacedAt { get; set; }   // UTC
        public string Bidder { get; set; } = string.Empty;   // already masked
    }

    // Everything the live part of the page needs. Reloaded by AJAX.
    public class BidPanelViewModel
    {
        public int ListingId { get; set; }
        public decimal StartingPrice { get; set; }
        public decimal CurrentBid { get; set; }
        public int BidCount { get; set; }
        public DateTime EndsAt { get; set; }   // UTC
        public bool IsHighBidder { get; set; }
        public List<BidRowViewModel> RecentBids { get; set; } = new();

        public bool IsEnded => EndsAt <= DateTime.UtcNow;
        public decimal DisplayPrice => CurrentBid > 0 ? CurrentBid : StartingPrice;
        public decimal MinimumNextBid => AuctionRules.MinimumNextBid(StartingPrice, CurrentBid);
    }

    // The static part of the page. Never changes after it loads.
    public class AuctionDetailsViewModel
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public string EvidenceType { get; set; } = string.Empty;
        public string VideoUrl { get; set; } = string.Empty;
        public string SellerName { get; set; } = string.Empty;
        public DateTime ListedAt { get; set; }
        public int DurationHours { get; set; }
        public bool IsOwn { get; set; }
        public BidPanelViewModel Panel { get; set; } = new();

        //Media
        public List<ListingMedia> Media { get; set; } = new();
    }
}