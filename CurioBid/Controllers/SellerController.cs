using CurioBid.Data;
using CurioBid.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Controllers
{
    [Authorize(Roles = "User")]
    public class SellerController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public SellerController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        // ---------- LIST MY LISTINGS ----------

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);

            var listings = await _db.Listings
                .Include(l => l.Reviewer)
                .Include(l => l.Category)
                .Where(l => l.SellerId == userId)
                .OrderByDescending(l => l.CreatedAt)
                .ToListAsync();

            return View(listings);
        }

        // ---------- CREATE ----------

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            return View(new ListingFormViewModel
            {
                Categories = await GetCategoryItemsAsync(null)
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ListingFormViewModel model)
        {
            await ValidateFormAsync(model, null);

            if (!ModelState.IsValid)
            {
                model.Categories = await GetCategoryItemsAsync(null);
                return View(model);
            }

            // The server picks the reviewer. The seller never chooses.
            var reviewerId = await PickReviewerAsync(model.CategoryId!.Value);
            if (reviewerId == null)
            {
                ModelState.AddModelError(nameof(model.CategoryId),
                    "No reviewer is available for this category right now. Please try another category.");
                model.Categories = await GetCategoryItemsAsync(null);
                return View(model);
            }

            var listing = new Listing
            {
                Title = model.Title.Trim(),
                CategoryId = model.CategoryId.Value,
                Description = model.Description.Trim(),
                StartingPrice = model.StartingPrice!.Value,
                DurationHours = model.DurationHours!.Value,
                EvidenceType = model.EvidenceType,
                VideoUrl = model.VideoUrl,
                ImageUrl = model.ImageUrl,
                SellerId = _userManager.GetUserId(User)!,
                ReviewerId = reviewerId
            };

            _db.Listings.Add(listing);
            await _db.SaveChangesAsync();

            TempData["Success"] = $"\"{listing.Title}\" was submitted and assigned to a reviewer.";
            return RedirectToAction(nameof(Index));
        }

        // ---------- DETAILS ----------

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var listing = await FindMyListingAsync(id);
            if (listing == null) return NotFound();

            return View(listing);
        }

        // ---------- EDIT (only when the reviewer asked for more proof) ----------

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var listing = await FindMyListingAsync(id);
            if (listing == null) return NotFound();

            if (listing.Status != ListingStatus.NeedsProof)
            {
                TempData["Error"] = "Only listings where the reviewer asked for more proof can be edited.";
                return RedirectToAction(nameof(Index));
            }

            return View(new ListingFormViewModel
            {
                Id = listing.Id,
                Title = listing.Title,
                CategoryId = listing.CategoryId,
                Description = listing.Description,
                StartingPrice = listing.StartingPrice,
                DurationHours = listing.DurationHours,
                EvidenceType = listing.EvidenceType,
                VideoUrl = listing.VideoUrl,
                ImageUrl = listing.ImageUrl,
                Categories = await GetCategoryItemsAsync(listing.CategoryId)
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(ListingFormViewModel model)
        {
            var listing = await FindMyListingAsync(model.Id);
            if (listing == null) return NotFound();

            if (listing.Status != ListingStatus.NeedsProof)
            {
                TempData["Error"] = "Only listings where the reviewer asked for more proof can be edited.";
                return RedirectToAction(nameof(Index));
            }

            // The listing's current category stays selectable even if it was hidden meanwhile
            await ValidateFormAsync(model, listing.CategoryId);

            if (!ModelState.IsValid)
            {
                model.Categories = await GetCategoryItemsAsync(listing.CategoryId);
                return View(model);
            }

            var newCategoryId = model.CategoryId!.Value;

            // Keep the same reviewer when possible. Otherwise pick a new one automatically.
            var keepReviewer = newCategoryId == listing.CategoryId
                && listing.ReviewerId != null
                && await IsEligibleReviewerAsync(listing.ReviewerId, newCategoryId);

            if (!keepReviewer)
            {
                var picked = await PickReviewerAsync(newCategoryId);
                if (picked == null)
                {
                    ModelState.AddModelError(nameof(model.CategoryId),
                        "No reviewer is available for this category right now.");
                    model.Categories = await GetCategoryItemsAsync(listing.CategoryId);
                    return View(model);
                }
                listing.ReviewerId = picked;
            }

            listing.Title = model.Title.Trim();
            listing.CategoryId = newCategoryId;
            listing.Description = model.Description.Trim();
            listing.StartingPrice = model.StartingPrice!.Value;
            listing.DurationHours = model.DurationHours!.Value;
            listing.EvidenceType = model.EvidenceType;
            listing.VideoUrl = model.VideoUrl;
            listing.ImageUrl = model.ImageUrl;

            listing.Status = ListingStatus.Pending;
            listing.ReviewedAt = null;

            await _db.SaveChangesAsync();

            TempData["Success"] = $"\"{listing.Title}\" was resubmitted for review.";
            return RedirectToAction(nameof(Index));
        }

        // ---------- helpers ----------

        private async Task<Listing?> FindMyListingAsync(int id)
        {
            var userId = _userManager.GetUserId(User);

            return await _db.Listings
                .Include(l => l.Reviewer)
                .Include(l => l.Category)
                .FirstOrDefaultAsync(l => l.Id == id && l.SellerId == userId);
        }

        // Categories a seller may submit to: active AND at least one reviewer who is not suspended.
        // alsoInclude lets an existing listing keep its current category even if it was hidden.
        private async Task<List<Category>> GetCategoryChoicesAsync(int? alsoInclude)
        {
            var now = DateTimeOffset.UtcNow;

            return await _db.Categories
                .AsNoTracking()
                .Where(c => (c.IsActive || c.Id == alsoInclude) &&
                            c.ReviewerLinks.Any(r => r.Reviewer!.LockoutEnd == null || r.Reviewer.LockoutEnd <= now))
                .OrderBy(c => c.Name)
                .ToListAsync();
        }

        private async Task<List<SelectListItem>> GetCategoryItemsAsync(int? alsoInclude)
        {
            var categories = await GetCategoryChoicesAsync(alsoInclude);
            return categories.Select(c => new SelectListItem(c.Name, c.Id.ToString())).ToList();
        }

        // The eligible reviewer in this category with the fewest open items. Ties are random.
        private async Task<string?> PickReviewerAsync(int categoryId)
        {
            var now = DateTimeOffset.UtcNow;

            return await _db.ReviewerCategories
                .Where(rc => rc.CategoryId == categoryId &&
                             (rc.Reviewer!.LockoutEnd == null || rc.Reviewer.LockoutEnd <= now))
                .Select(rc => new
                {
                    rc.ReviewerId,
                    Load = _db.Listings.Count(l => l.ReviewerId == rc.ReviewerId &&
                               (l.Status == ListingStatus.Pending || l.Status == ListingStatus.NeedsProof))
                })
                .OrderBy(x => x.Load)
                .ThenBy(x => Guid.NewGuid())
                .Select(x => x.ReviewerId)
                .FirstOrDefaultAsync();
        }

        private async Task<bool> IsEligibleReviewerAsync(string reviewerId, int categoryId)
        {
            var now = DateTimeOffset.UtcNow;

            return await _db.ReviewerCategories.AnyAsync(rc =>
                rc.CategoryId == categoryId &&
                rc.ReviewerId == reviewerId &&
                (rc.Reviewer!.LockoutEnd == null || rc.Reviewer.LockoutEnd <= now));
        }

        private async Task ValidateFormAsync(ListingFormViewModel model, int? alsoInclude)
        {
            if (!ListingOptions.EvidenceTypes.Contains(model.EvidenceType))
            {
                ModelState.AddModelError(nameof(model.EvidenceType), "Choose a valid evidence type.");
            }

            if (model.CategoryId.HasValue)
            {
                var choices = await GetCategoryChoicesAsync(alsoInclude);
                if (!choices.Any(c => c.Id == model.CategoryId.Value))
                {
                    ModelState.AddModelError(nameof(model.CategoryId), "Choose a valid category.");
                }
            }
        }
    }
}