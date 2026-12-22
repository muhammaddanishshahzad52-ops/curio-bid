using CurioBid.Data;
using CurioBid.Models;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Services
{
    // Runs for the whole life of the app. Every 20 seconds it closes auctions whose time is up.
    public class AuctionCloserService : BackgroundService
    {
        private static readonly TimeSpan Interval = TimeSpan.FromSeconds(20);

        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<AuctionCloserService> _log;

        public AuctionCloserService(IServiceScopeFactory scopes, ILogger<AuctionCloserService> log)
        {
            _scopes = scopes;
            _log = log;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(Interval);

            try
            {
                do
                {
                    await TickAsync(stoppingToken);
                }
                while (await timer.WaitForNextTickAsync(stoppingToken));
            }
            catch (OperationCanceledException)
            {
                // the app is shutting down
            }
        }

        private async Task TickAsync(CancellationToken ct)
        {
            try
            {
                List<int> dueIds;

                using (var scope = _scopes.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    var now = DateTime.UtcNow;

                    dueIds = await db.Listings
                        .AsNoTracking()
                        .Where(l => l.Status == ListingStatus.Approved && !l.IsClosed && l.AuctionEndsAt <= now)
                        .Select(l => l.Id)
                        .ToListAsync(ct);
                }

                foreach (var id in dueIds)
                {
                    try
                    {
                        await CloseOneAsync(id, ct);
                    }
                    catch (Exception ex)
                    {
                        _log.LogError(ex, "Could not close listing {Id}", id);   // try again next tick
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Auction closer tick failed");
            }
        }

        // Each auction gets its own scope, so one failure never affects the others
        private async Task CloseOneAsync(int id, CancellationToken ct)
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var notifier = scope.ServiceProvider.GetRequiredService<INotificationService>();
            var wallets = scope.ServiceProvider.GetRequiredService<IWalletService>();

            var listing = await db.Listings.FirstOrDefaultAsync(l => l.Id == id && !l.IsClosed, ct);
            if (listing == null) return;

            listing.IsClosed = true;
            listing.ClosedAt = DateTime.UtcNow;

            var staged = new List<Notification>();

            if (listing.HighBidderId != null && listing.CurrentBid > 0)
            {
                db.Conversations.Add(new Conversation
                {
                    ListingId = listing.Id,
                    SellerId = listing.SellerId,
                    BuyerId = listing.HighBidderId
                });

                // ---- wallet settlement (staged in the same DbContext transaction) ----
                var winnerWallet = await wallets.GetOrCreateAsync(listing.HighBidderId);
                wallets.Charge(winnerWallet, listing.CurrentBid, listing.Id,
                    $"Payment for won auction \"{listing.Title}\"");

                var sellerWallet = await wallets.GetOrCreateAsync(listing.SellerId);
                wallets.CreditSeller(sellerWallet, listing.CurrentBid, listing.Id,
                    $"Sale proceeds for \"{listing.Title}\"");

                var fee = WalletRules.FeeFor(listing.CurrentBid);
                if (fee > 0)
                {
                    wallets.TakePlatformFee(sellerWallet, fee, listing.Id,
                        $"Platform fee ({WalletRules.PlatformFeePercent * 100:0.##}%) on \"{listing.Title}\"");
                }
                // ---------------------------------------------------------------------

                staged.Add(notifier.Stage(
                    listing.HighBidderId, NotificationType.AuctionWon,
                    "You won the auction!",
                    $"You won \"{listing.Title}\" with a bid of ${listing.CurrentBid:N2}. Chat with the seller to arrange delivery.",
                    $"/Chat/Open/{listing.Id}", listing.Id));

                staged.Add(notifier.Stage(
                    listing.SellerId, NotificationType.AuctionSold,
                    "Your item sold",
                    $"\"{listing.Title}\" sold for ${listing.CurrentBid:N2}. Chat with the winner to arrange delivery.",
                    $"/Chat/Open/{listing.Id}", listing.Id));
            }
            else
            {
                staged.Add(notifier.Stage(
                    listing.SellerId, NotificationType.AuctionEndedNoBids,
                    "Auction ended with no bids",
                    $"\"{listing.Title}\" received no bids.",
                    $"/Seller/Details/{listing.Id}", listing.Id));
            }

            try
            {
                // Listing + conversation + notifications + wallet charge + seller credit + fee
                // all commit atomically or roll back together.
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                // A bid or another wallet update landed in the same instant.
                // Nothing was saved, so no double-spend. Next tick retries fresh.
                _log.LogInformation("Listing {Id} or wallet changed while closing, will retry", id);
                return;
            }

            await notifier.PushAsync(staged);
        }
    }
}