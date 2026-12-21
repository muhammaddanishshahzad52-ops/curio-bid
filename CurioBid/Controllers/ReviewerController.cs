using CurioBid.Data;
using CurioBid.Models;
using CurioBid.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Controllers
{
    [Authorize(Roles = "Reviewer")]
    public class ReviewerController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly INotificationService _notifier;

        public ReviewerController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, INotificationService notifier)
        {
            _db = db;
            _userManager = userManager;
            _notifier = notifier;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var me = _userManager.GetUserId(User);

            var mine = _db.Listings
                .Include(l => l.Seller)
                .Include(l => l.Category)
                .Where(l => l.ReviewerId == me);

            var model = new ReviewerQueueViewModel
            {
                Pending = await mine
                    .Where(l => l.Status == ListingStatus.Pending)
                    .OrderBy(l => l.CreatedAt)
                    .ToListAsync(),

                Reviewed = await mine
                    .Where(l => l.Status != ListingStatus.Pending)
                    .OrderByDescending(l => l.ReviewedAt)
                    .Take(10)
                    .ToListAsync()
            };

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Review(int id)
        {
            var listing = await FindMyListingAsync(id);
            if (listing == null) return NotFound();

            if (listing.Status != ListingStatus.Pending)
            {
                TempData["Error"] = "This listing has already been decided.";
                return RedirectToAction(nameof(Index));
            }

            return View(listing);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Review(ReviewDecisionViewModel model)
        {
            var listing = await FindMyListingAsync(model.ListingId);
            if (listing == null) return NotFound();

            if (listing.Status != ListingStatus.Pending)
            {
                TempData["Error"] = "This listing has already been decided.";
                return RedirectToAction(nameof(Index));
            }

            if (!ModelState.IsValid)
            {
                TempData["Error"] = "Invalid decision, or the note is longer than 500 characters.";
                return RedirectToAction(nameof(Review), new { id = listing.Id });
            }

            var note = model.Note?.Trim();

            switch (model.Decision)
            {
                case "approve":
                    listing.Status = ListingStatus.Approved;
                    listing.AuctionEndsAt = DateTime.UtcNow.AddHours(listing.DurationHours);
                    break;

                case "reject":
                case "needsproof":
                    if (string.IsNullOrWhiteSpace(note))
                    {
                        TempData["Error"] = "Please write a note so the seller knows why.";
                        return RedirectToAction(nameof(Review), new { id = listing.Id });
                    }
                    listing.Status = model.Decision == "reject"
                        ? ListingStatus.Rejected
                        : ListingStatus.NeedsProof;
                    break;

                default:
                    return BadRequest();
            }

            listing.ReviewerNote = note;
            listing.ReviewedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            var (type, title) = listing.Status switch
            {
                ListingStatus.Approved => (NotificationType.ListingApproved, "Your listing was approved"),
                ListingStatus.Rejected => (NotificationType.ListingRejected, "Your listing was rejected"),
                _ => (NotificationType.ListingNeedsProof, "More proof requested")
            };

            var text = $"\"{listing.Title}\"" + (string.IsNullOrWhiteSpace(note) ? "" : $": {note}");
            var link = listing.Status == ListingStatus.Approved
                ? $"/Auctions/Details/{listing.Id}"
                : $"/Seller/Details/{listing.Id}";

            await _notifier.CreateAsync(listing.SellerId, type, title, text, link, listing.Id);

            TempData["Success"] = listing.Status switch
            {
                ListingStatus.Approved => $"\"{listing.Title}\" was approved.",
                ListingStatus.Rejected => $"\"{listing.Title}\" was rejected.",
                _ => $"More proof was requested for \"{listing.Title}\"."
            };

            return RedirectToAction(nameof(Index));
        }

        private async Task<Listing?> FindMyListingAsync(int id)
        {
            var me = _userManager.GetUserId(User);

            return await _db.Listings
                .Include(l => l.Seller)
                .Include(l => l.Category)
                .Include(l => l.Media)
                .FirstOrDefaultAsync(l => l.Id == id && l.ReviewerId == me);
        }
    }
}