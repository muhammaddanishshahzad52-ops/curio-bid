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
                // e.g. the database is not migrated yet. Keep the app alive and retry.
                _log.LogError(ex, "Auction closer tick failed");
            }
        }

        // Each auction gets its own scope, so one failure never affects the others
        private async Task CloseOneAsync(int id, CancellationToken ct)
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var notifier = scope.ServiceProvider.GetRequiredService<INotificationService>();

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
                // The listing, the conversation and the notifications are saved together or not at all
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                // A bid landed in the same instant. The next tick retries with fresh data.
                _log.LogInformation("Listing {Id} changed while closing, will retry", id);
                return;
            }

            await notifier.PushAsync(staged);
        }
    }
}