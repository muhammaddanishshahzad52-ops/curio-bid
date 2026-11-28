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

        // Full page: every live auction
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var auctions = await GetAuctionsAsync(null);
            return View(auctions);
        }

        // AJAX endpoint: returns only the list HTML, not a whole page
        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> Filter(string[]? categories)
        {
            // No boxes ticked = show nothing (same behaviour as the old page)
            var auctions = await GetAuctionsAsync(categories ?? Array.Empty<string>());
            return PartialView("_AuctionList", auctions);
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        private async Task<List<AuctionCardViewModel>> GetAuctionsAsync(string[]? categories)
        {
            var now = DateTime.UtcNow;
            var me = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var query = _db.Listings
                .AsNoTracking()
                .Where(l => l.Status == ListingStatus.Approved && l.AuctionEndsAt > now);

            if (categories != null)
            {
                query = query.Where(l => categories.Contains(l.Category));
            }

            // Select() turns each row straight into a card model; SQL does the bid count
            return await query
                .OrderBy(l => l.AuctionEndsAt)
                .Select(l => new AuctionCardViewModel
                {
                    Id = l.Id,
                    Title = l.Title,
                    Category = l.Category,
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