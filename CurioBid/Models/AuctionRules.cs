namespace CurioBid.Models
{
    public static class AuctionRules
    {
        public const decimal MinIncrement = 10m;

        // First bid: at least the starting price. Later bids: at least current + increment.
        public static decimal MinimumNextBid(decimal startingPrice, decimal currentBid)
            => currentBid <= 0 ? startingPrice : currentBid + MinIncrement;
    }
}