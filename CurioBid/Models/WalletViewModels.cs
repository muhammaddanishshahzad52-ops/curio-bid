namespace CurioBid.Models
{
    public class WalletIndexViewModel
    {
        public decimal Balance { get; set; }
        public decimal ActiveHolds { get; set; }
        public decimal Available => Balance - ActiveHolds;
        public List<WalletTxRowViewModel> Transactions { get; set; } = new();
    }

    public class WalletTxRowViewModel
    {
        public WalletTransactionType Type { get; set; }
        public decimal Amount { get; set; }
        public decimal BalanceAfter { get; set; }
        public decimal HoldsAfter { get; set; }
        public int? ListingId { get; set; }
        public string Note { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class RechargeViewModel
    {
        public decimal Amount { get; set; }
    }
}
