using System.ComponentModel.DataAnnotations;

namespace CurioBid.Models
{
    // One wallet per account. Money is fake (demo) but accounted for properly.
    public class Wallet
    {
        public int Id { get; set; }

        public string UserId { get; set; } = string.Empty;
        public ApplicationUser? User { get; set; }

        public decimal Balance { get; set; }        // decimal(18,2)
        public decimal ActiveHolds { get; set; }    // decimal(18,2): money locked by live bids

        // Optimistic concurrency: concurrent bids / closes on the same wallet fail loudly
        // instead of silently double-spending.
        [Timestamp]
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public decimal AvailableBalance => Balance - ActiveHolds;

        public ICollection<WalletTransaction> Transactions { get; set; } = new List<WalletTransaction>();
    }

    public enum WalletTransactionType
    {
        Recharge,      // fake money added by the user
        Hold,          // locked by placing a bid
        Release,       // returned after being outbid
        Charge,        // the winner actually pays
        SellerCredit,  // the seller receives the sale price
        PlatformFee    // optional commission taken from the sale
    }

    public class WalletTransaction
    {
        public int Id { get; set; }

        public int WalletId { get; set; }
        public Wallet? Wallet { get; set; }

        public WalletTransactionType Type { get; set; }
        public decimal Amount { get; set; }        // always positive; the type carries the sign
        public decimal BalanceAfter { get; set; } // wallet balance right after this entry
        public decimal HoldsAfter { get; set; }    // active holds right after this entry

        public int? ListingId { get; set; }        // the auction that caused it, when applicable
        public string Note { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public static class WalletRules
    {
        public const decimal MinRecharge = 1m;
        public const decimal MaxRecharge = 10_000m;

        // Commission kept by the platform, taken from the seller's proceeds.
        // Set to 0 to disable (no PlatformFee rows are written when the fee is 0).
        public const decimal PlatformFeePercent = 0.02m;   // 2%

        public static decimal FeeFor(decimal salePrice)
            => decimal.Round(salePrice * PlatformFeePercent, 2, MidpointRounding.AwayFromZero);
    }
}
