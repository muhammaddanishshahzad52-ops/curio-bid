using CurioBid.Data;
using CurioBid.Extensions;
using CurioBid.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.ViewComponents
{
    public class RecentlyViewedViewComponent : ViewComponent
    {
        private readonly ApplicationDbContext _db;

        public RecentlyViewedViewComponent(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            var ids = HttpContext.Session.GetObject<List<int>>("recent");
            if (ids == null || ids.Count == 0) return Content(string.Empty);

            var now = DateTime.UtcNow;

            var items = await _db.Listings
                .AsNoTracking()
                .Where(l => ids.Contains(l.Id) && l.Status == ListingStatus.Approved
                            && !l.IsClosed && l.AuctionEndsAt > now)
                .Select(l => new RecentItemViewModel
                {
                    Id = l.Id,
                    Title = l.Title,
                    ImageUrl = l.ImageUrl,
                    Price = l.CurrentBid > 0 ? l.CurrentBid : l.StartingPrice
                })
                .ToListAsync();

            if (items.Count == 0) return Content(string.Empty);

            // Most recently viewed first
            items = items.OrderBy(i => ids.IndexOf(i.Id)).ToList();
            return View(items);
        }
    }
}