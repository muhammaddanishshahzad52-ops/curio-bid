using System.ComponentModel.DataAnnotations;

namespace CurioBid.Models
{
    // Everything one auction card needs, and nothing more
    public class AuctionCardViewModel
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public decimal StartingPrice { get; set; }
        public decimal CurrentBid { get; set; }
        public int BidCount { get; set; }
        public DateTime EndsAt { get; set; }   // UTC
        public bool IsOwn { get; set; }        // the logged-in user is the seller

        public decimal DisplayPrice => CurrentBid > 0 ? CurrentBid : StartingPrice;
        public decimal MinimumNextBid => AuctionRules.MinimumNextBid(StartingPrice, CurrentBid);
    }

    // The JSON body the bid modal posts
    public class PlaceBidRequest
    {
        [Range(1, int.MaxValue)]
        public int ListingId { get; set; }

        [Range(typeof(decimal), "1", "10000000")]
        public decimal Amount { get; set; }
    }
}