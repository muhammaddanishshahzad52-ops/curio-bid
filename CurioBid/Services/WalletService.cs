using CurioBid.Data;
using CurioBid.Models;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Services
{
    public interface IWalletService
    {
        // Finds the user's wallet, or creates (stages) one. The caller saves.
        Task<Wallet> GetOrCreateAsync(string userId);

        // Plain read-only view (no staging, no tracking).
        Task<Wallet?> FindReadOnlyAsync(string userId);

        // The operations below only STAGE changes on the scoped DbContext.
        // Callers include them in their own SaveChangesAsync so the wallet update,
        // the bid and the listing change commit as ONE database transaction.
        void Recharge(Wallet wallet, decimal amount, string note);
        void PlaceHold(Wallet wallet, decimal amount, int listingId, string note);
        void ReleaseHold(Wallet wallet, decimal amount, int listingId, string note);
        void Charge(Wallet wallet, decimal amount, int listingId, string note);
        void CreditSeller(Wallet wallet, decimal amount, int listingId, string note);
        void TakePlatformFee(Wallet wallet, decimal amount, int listingId, string note);
    }

    public class WalletService : IWalletService
    {
        private readonly ApplicationDbContext _db;

        public WalletService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<Wallet> GetOrCreateAsync(string userId)
        {
            var wallet = await _db.Wallets.FirstOrDefaultAsync(w => w.UserId == userId);
            if (wallet == null)
            {
                wallet = new Wallet { UserId = userId };
                _db.Wallets.Add(wallet);
            }
            return wallet;
        }

        public async Task<Wallet?> FindReadOnlyAsync(string userId)
            => await _db.Wallets.AsNoTracking().FirstOrDefaultAsync(w => w.UserId == userId);

        public void Recharge(Wallet wallet, decimal amount, string note)
        {
            wallet.Balance += amount;
            Add(wallet, WalletTransactionType.Recharge, amount, note, null);
        }

        public void PlaceHold(Wallet wallet, decimal amount, int listingId, string note)
        {
            wallet.ActiveHolds += amount;
            Add(wallet, WalletTransactionType.Hold, amount, note, listingId);
        }

        public void ReleaseHold(Wallet wallet, decimal amount, int listingId, string note)
        {
            wallet.ActiveHolds = Math.Max(0, wallet.ActiveHolds - amount);
            Add(wallet, WalletTransactionType.Release, amount, note, listingId);
        }

        public void Charge(Wallet wallet, decimal amount, int listingId, string note)
        {
            wallet.ActiveHolds = Math.Max(0, wallet.ActiveHolds - amount);
            wallet.Balance -= amount;
            Add(wallet, WalletTransactionType.Charge, amount, note, listingId);
        }

        public void CreditSeller(Wallet wallet, decimal amount, int listingId, string note)
        {
            wallet.Balance += amount;
            Add(wallet, WalletTransactionType.SellerCredit, amount, note, listingId);
        }

        public void TakePlatformFee(Wallet wallet, decimal amount, int listingId, string note)
        {
            wallet.Balance -= amount;
            Add(wallet, WalletTransactionType.PlatformFee, amount, note, listingId);
        }

        // Every change writes an audit row with the resulting balance/holds snapshot.
        private void Add(Wallet wallet, WalletTransactionType type, decimal amount, string note, int? listingId)
            => _db.WalletTransactions.Add(new WalletTransaction
            {
                Wallet = wallet,          // navigation: EF fixes up WalletId even before the save
                Type = type,
                Amount = amount,
                BalanceAfter = wallet.Balance,
                HoldsAfter = wallet.ActiveHolds,
                ListingId = listingId,
                Note = Cut(note, 300)
            });

        private static string Cut(string text, int max)
            => text.Length <= max ? text : text[..(max - 1)] + "…";
    }
}
