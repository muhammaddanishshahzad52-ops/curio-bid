using System.Diagnostics;
using System.Security.Claims;
using CurioBid.Data;
using CurioBid.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _db;

        public HomeController(ApplicationDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var now = DateTime.UtcNow;
            var nowOffset = DateTimeOffset.UtcNow;

            var filterCategories = await _db.Categories
                .AsNoTracking()
                .Where(c =>
                    (c.IsActive && c.ReviewerLinks.Any(r => r.Reviewer!.LockoutEnd == null || r.Reviewer.LockoutEnd <= nowOffset))
                    || c.Listings.Any(l => l.Status == ListingStatus.Approved && l.AuctionEndsAt > now))
                .OrderBy(c => c.Name)
                .ToListAsync();

            var model = new HomeIndexViewModel
            {
                Auctions = await GetAuctionsAsync(null),
                FilterCategories = filterCategories
            };

            return View(model);
        }

        // AJAX endpoint: returns only the list HTML
        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> Filter(int[]? categories)
        {
            var auctions = await GetAuctionsAsync(categories ?? Array.Empty<int>());
            return PartialView("_AuctionList", auctions);
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        private async Task<List<AuctionCardViewModel>> GetAuctionsAsync(int[]? categories)
        {
            var now = DateTime.UtcNow;
            var me = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var query = _db.Listings
                .AsNoTracking()
                .Where(l => l.Status == ListingStatus.Approved && l.AuctionEndsAt > now);

            if (categories != null)
            {
                query = query.Where(l => categories.Contains(l.CategoryId));
            }

            return await query
                .OrderBy(l => l.AuctionEndsAt)
                .Select(l => new AuctionCardViewModel
                {
                    Id = l.Id,
                    Title = l.Title,
                    Category = l.Category!.Name,
                    Description = l.Description,
                    ImageUrl = l.ImageUrl,
                    StartingPrice = l.StartingPrice,
                    CurrentBid = l.CurrentBid,
                    BidCount = l.Bids.Count,
                    EndsAt = l.AuctionEndsAt!.Value,
                    IsOwn = l.SellerId == me
                })
                .ToListAsync();
        }
    }
}