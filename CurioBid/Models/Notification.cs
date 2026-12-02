namespace CurioBid.Models
{
    public enum NotificationType
    {
        AuctionWon,
        AuctionSold,
        AuctionEndedNoBids,
        Outbid,
        ListingApproved,
        ListingRejected,
        ListingNeedsProof,
        NewMessage
    }

    public class Notification
    {
        public int Id { get; set; }

        public string UserId { get; set; } = string.Empty;
        public ApplicationUser? User { get; set; }

        public NotificationType Type { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? LinkUrl { get; set; }   // a local path such as /Auctions/Details/5
        public int? ListingId { get; set; }

        public bool IsRead { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}