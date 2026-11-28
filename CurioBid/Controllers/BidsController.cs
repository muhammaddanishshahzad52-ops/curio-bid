using System.Security.Claims;
using CurioBid.Data;
using CurioBid.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Controllers
{
    [Authorize(Roles = "User")]
    public class BidsController : Controller
    {
        private readonly ApplicationDbContext _db;

        public BidsController(ApplicationDbContext db)
        {
            _db = db;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Place([FromBody] PlaceBidRequest? request)
        {
            if (request == null || !ModelState.IsValid)
                return BadRequest(Fail("Invalid bid."));

            // Whole dollars and cents only
            if (decimal.Round(request.Amount, 2) != request.Amount)
                return BadRequest(Fail("Enter an amount with at most 2 decimal places."));

            var me = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

            var listing = await _db.Listings.FirstOrDefaultAsync(l => l.Id == request.ListingId);

            if (listing == null || listing.Status != ListingStatus.Approved)
                return NotFound(Fail("This auction is no longer available."));

            if (listing.SellerId == me)
                return BadRequest(Fail("You cannot bid on your own listing."));

            if (listing.AuctionEndsAt == null || listing.AuctionEndsAt <= DateTime.UtcNow)
                return BadRequest(Fail("This auction has ended."));

            if (listing.HighBidderId == me)
                return BadRequest(Fail("You are already the highest bidder."));

            var minimum = AuctionRules.MinimumNextBid(listing.StartingPrice, listing.CurrentBid);
            if (request.Amount < minimum)
                return BadRequest(Fail($"Your bid must be at least ${minimum:N2}.", minimum));

            // Update the listing and record the bid in ONE save (one transaction)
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
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                // Someone else changed this listing between our read and our save
                return Conflict(Fail("Someone else just placed a bid. Check the new price and try again."));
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
