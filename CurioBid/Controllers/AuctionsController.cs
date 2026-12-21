using System.Security.Claims;
using CurioBid.Data;
using CurioBid.Extensions;
using CurioBid.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Controllers
{
    public class AuctionsController : Controller
    {
        private readonly ApplicationDbContext _db;

        public AuctionsController(ApplicationDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var me = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var listing = await _db.Listings
                .AsNoTracking()
                .Include(l => l.Category)
                .Include(l => l.Seller)
                .Include(l => l.Media)
                .FirstOrDefaultAsync(l => l.Id == id && l.Status == ListingStatus.Approved);

            if (listing == null) return NotFound();

            RememberViewed(id);

            var firstName = (listing.Seller?.FullName ?? "Seller")
                .Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "Seller";

            var model = new AuctionDetailsViewModel
            {
                Id = listing.Id,
                Title = listing.Title,
                CategoryName = listing.Category?.Name ?? "",
                Description = listing.Description,
                ImageUrl = listing.ImageUrl,
                EvidenceType = listing.EvidenceType,
                VideoUrl = listing.VideoUrl,
                SellerName = firstName,
                ListedAt = listing.ReviewedAt ?? listing.CreatedAt,
                DurationHours = listing.DurationHours,
                IsOwn = listing.SellerId == me,
                Panel = await BuildPanelAsync(listing, me),
                Media = listing.Media.OrderBy(m => m.UploadedAt).ToList(),
            };

            return View(model);
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> BidPanel(int id)
        {
            if (Request.Headers["X-Requested-With"] != "XMLHttpRequest")
            {
                return RedirectToAction(nameof(Details), new { id });
            }

            var me = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var listing = await _db.Listings
                .AsNoTracking()
                .FirstOrDefaultAsync(l => l.Id == id && l.Status == ListingStatus.Approved);

            if (listing == null) return NotFound();

            return PartialView("_BidPanel", await BuildPanelAsync(listing, me));
        }

        // Session: the last 5 coins this visitor opened, newest first
        private void RememberViewed(int id)
        {
            var recent = HttpContext.Session.GetObject<List<int>>("recent") ?? new List<int>();

            recent.Remove(id);
            recent.Insert(0, id);
            if (recent.Count > 5) recent = recent.Take(5).ToList();

            HttpContext.Session.SetObject("recent", recent);
        }

        private async Task<BidPanelViewModel> BuildPanelAsync(Listing listing, string? me)
        {
            var rows = await _db.Bids
                .AsNoTracking()
                .Where(b => b.ListingId == listing.Id)
                .OrderByDescending(b => b.Amount)
                .ThenByDescending(b => b.PlacedAt)
                .Take(10)
                .Select(b => new { b.Amount, b.PlacedAt, b.BidderId, Name = b.Bidder!.FullName })
                .ToListAsync();

            return new BidPanelViewModel
            {
                ListingId = listing.Id,
                StartingPrice = listing.StartingPrice,
                CurrentBid = listing.CurrentBid,
                BidCount = await _db.Bids.CountAsync(b => b.ListingId == listing.Id),
                EndsAt = listing.AuctionEndsAt ?? DateTime.UtcNow,
                IsHighBidder = me != null && listing.HighBidderId == me,
                RecentBids = rows.Select(r => new BidRowViewModel
                {
                    Amount = r.Amount,
                    PlacedAt = r.PlacedAt,
                    Bidder = r.BidderId == me ? "You" : Mask(r.Name)
                }).ToList()
            };
        }

        private static string Mask(string? fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName)) return "Bidder";

            return string.Join(" ", fullName
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p[0] + "***"));
        }
    }
}