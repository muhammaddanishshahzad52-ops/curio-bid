namespace CurioBid.Models
{
    public class Bid
    {
        public int Id { get; set; }

        public int ListingId { get; set; }
        public Listing? Listing { get; set; }

        public string BidderId { get; set; } = string.Empty;
        public ApplicationUser? Bidder { get; set; }

        public decimal Amount { get; set; }
        public DateTime PlacedAt { get; set; } = DateTime.UtcNow;
    }
}