using System.Diagnostics;
using System.Security.Claims;
using CurioBid.Data;
using CurioBid.Models;
using CurioBid.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly ICategoryCache _categoryCache;

        public HomeController(ApplicationDbContext db, ICategoryCache categoryCache)
        {
            _db = db;
            _categoryCache = categoryCache;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var model = new HomeIndexViewModel
            {
                Auctions = await GetAuctionsAsync(null),
                FilterCategories = await _categoryCache.GetFilterCategoriesAsync()   // served from memory
            };

            return View(model);
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> Filter(int[]? categories)
        {
            if (Request.Headers["X-Requested-With"] != "XMLHttpRequest")
            {
                return RedirectToAction(nameof(Index));
            }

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
                .Where(l => l.Status == ListingStatus.Approved && !l.IsClosed && l.AuctionEndsAt > now);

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