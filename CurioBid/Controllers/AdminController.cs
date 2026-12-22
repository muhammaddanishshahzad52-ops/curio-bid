using CurioBid.Data;
using CurioBid.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _db;

        public AdminController(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            var now = DateTime.UtcNow;
            var nowOffset = DateTimeOffset.UtcNow;

            var vm = new AdminDashboardViewModel
            {
                TotalUsers = await _db.Users.CountAsync(u => !u.IsDeleted),
                ActiveAuctions = await _db.Listings.CountAsync(l =>
                    l.Status == ListingStatus.Approved && !l.IsClosed && l.AuctionEndsAt > now),
                PendingReviews = await _db.Listings.CountAsync(l =>
                    l.Status == ListingStatus.Pending || l.Status == ListingStatus.NeedsProof),
                ActiveCategories = await _db.Categories.CountAsync(c => c.IsActive),
                TotalEscrowHeld = await _db.Wallets.SumAsync(w => (decimal?)w.ActiveHolds) ?? 0m,
                RecentUsers = await _db.Users
                    .AsNoTracking()
                    .OrderByDescending(u => u.CreatedAt)
                    .Take(6)
                    .Select(u => new AdminUserSummary
                    {
                        Id = u.Id,
                        FullName = u.FullName,
                        Email = u.Email ?? string.Empty,
                        IsSuspended = u.IsDeleted || (u.LockoutEnd != null && u.LockoutEnd > nowOffset),
                        CreatedAt = u.CreatedAt
                    })
                    .ToListAsync(),
                RecentListings = await _db.Listings
                    .AsNoTracking()
                    .OrderByDescending(l => l.CreatedAt)
                    .Take(6)
                    .Select(l => new AdminListingSummary
                    {
                        Id = l.Id,
                        Title = l.Title,
                        CategoryName = l.Category != null ? l.Category.Name : "Uncategorized",
                        Status = l.Status,
                        DisplayPrice = l.CurrentBid > 0 ? l.CurrentBid : l.StartingPrice,
                        CreatedAt = l.CreatedAt
                    })
                    .ToListAsync()
            };

            return View(vm);
        }
    }
}
