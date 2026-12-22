using System.Security.Claims;
using CurioBid.Data;
using CurioBid.Models;
using CurioBid.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Controllers
{
    [Authorize(Roles = "User")]
    public class BidsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly INotificationService _notifier;
        private readonly IWalletService _wallets;
        private readonly ILogger<BidsController> _log;

        public BidsController(ApplicationDbContext db, INotificationService notifier,
            IWalletService wallets, ILogger<BidsController> log)
        {
            _db = db;
            _notifier = notifier;
            _wallets = wallets;
            _log = log;
        }

        // ---------- MY BIDS ----------

        [HttpGet]
        public async Task<IActionResult> Mine()
        {
            var me = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var now = DateTime.UtcNow;

            var rows = await _db.Listings
                .AsNoTracking()
                .Where(l => l.Bids.Any(b => b.BidderId == me))
                .Select(l => new MyBidRowViewModel
                {
                    ListingId = l.Id,
                    Title = l.Title,
                    Category = l.Category!.Name,
                    ImageUrl = l.ImageUrl,
                    MyHighest = l.Bids.Where(b => b.BidderId == me).Max(b => b.Amount),
                    CurrentBid = l.CurrentBid,
                    IsHighBidder = l.HighBidderId == me,
                    EndsAt = l.AuctionEndsAt ?? now,
                    IsClosed = l.IsClosed || (l.AuctionEndsAt != null && l.AuctionEndsAt <= now)
                })
                .ToListAsync();

            return View(rows.OrderBy(r => r.IsClosed).ThenBy(r => r.EndsAt).ToList());
        }

        // ---------- PLACE A BID (AJAX) ----------

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Place([FromBody] PlaceBidRequest? request)
        {
            if (request == null || !ModelState.IsValid)
                return BadRequest(Fail("Invalid bid."));

            if (decimal.Round(request.Amount, 2) != request.Amount)
                return BadRequest(Fail("Enter an amount with at most 2 decimal places."));

            var me = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

            var listing = await _db.Listings.FirstOrDefaultAsync(l => l.Id == request.ListingId);

            if (listing == null || listing.Status != ListingStatus.Approved)
                return NotFound(Fail("This auction is no longer available."));

            if (listing.SellerId == me)
                return BadRequest(Fail("You cannot bid on your own listing."));

            if (listing.IsClosed || listing.AuctionEndsAt == null || listing.AuctionEndsAt <= DateTime.UtcNow)
                return BadRequest(Fail("This auction has ended."));

            if (listing.HighBidderId == me)
                return BadRequest(Fail("You are already the highest bidder."));

            var minimum = AuctionRules.MinimumNextBid(listing.StartingPrice, listing.CurrentBid);
            if (request.Amount < minimum)
                return BadRequest(Fail($"Your bid must be at least ${minimum:N2}.", minimum));

            // ---- wallet: the bid amount must be covered by the available balance ----
            var wallet = await _wallets.GetOrCreateAsync(me);

            if (wallet.AvailableBalance < request.Amount)
            {
                return BadRequest(Fail(
                    $"Insufficient wallet balance. Available: ${wallet.AvailableBalance:N2}, " +
                    $"bid required: ${request.Amount:N2}. Recharge your wallet first."));
            }

            var previousHighBidderId = listing.HighBidderId;
            var previousAmount = listing.CurrentBid;

            // Being outbid frees the previous high bidder's hold for this auction.
            if (previousHighBidderId != null)
            {
                var prevWallet = await _wallets.GetOrCreateAsync(previousHighBidderId);
                _wallets.ReleaseHold(prevWallet, previousAmount, listing.Id,
                    $"Hold released: outbid on \"{listing.Title}\"");
            }

            // My own bid locks the money until I am outbid or the auction closes.
            _wallets.PlaceHold(wallet, request.Amount, listing.Id,
                $"Hold for bid on \"{listing.Title}\"");

            listing.CurrentBid = request.Amount;
            listing.HighBidderId = me;
            _db.Bids.Add(new Bid
            {
                ListingId = listing.Id,
                BidderId = me,
                Amount = request.Amount
            });

            try
            {
                // Wallet hold + release + bid + listing all commit as ONE database transaction.
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                // The wallet or the listing changed under us (e.g. two bids at once):
                // nothing was saved, so no money was double-spent.
                return Conflict(Fail("Someone just acted on this auction or your wallet changed. Check the new price and try again."));
            }

            // Tell the person who was just outbid. The bid is already saved, so a failure here must not fail the request.
            if (previousHighBidderId != null)
            {
                try
                {
                    await _notifier.CreateAsync(
                        previousHighBidderId, NotificationType.Outbid,
                        "You've been outbid",
                        $"Someone bid ${request.Amount:N2} on \"{listing.Title}\".",
                        $"/Auctions/Details/{listing.Id}", listing.Id);
                }
                catch (Exception ex)
                {
                    _log.LogWarning(ex, "Could not create the outbid notification");
                }
            }

            return Ok(new
            {
                ok = true,
                message = $"Your bid of ${request.Amount:N2} was placed.",
                currentBid = listing.CurrentBid,
                minimumNextBid = AuctionRules.MinimumNextBid(listing.StartingPrice, listing.CurrentBid)
            });
        }

        private static object Fail(string message, decimal? minimumNextBid = null)
            => new { ok = false, message, minimumNextBid };
    }
}