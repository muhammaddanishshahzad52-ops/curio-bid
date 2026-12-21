using CurioBid.Data;
using CurioBid.Models;
using CurioBid.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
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
        private readonly IMediaService _media;

        public SellerController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, IMediaService media)
        {
            _db = db;
            _userManager = userManager;
            _media = media;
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
        [RequestSizeLimit(MediaRules.MaxRequestBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = MediaRules.MaxRequestBytes)]
        public async Task<IActionResult> Create(ListingFormViewModel model)
        {
            await ValidateFormAsync(model, null);

            var photos = RealFiles(model.Photos);
            var video = model.Video is { Length: > 0 } ? model.Video : null;

            var checks = await ValidateUploadsAsync(model, photos, video, keptPhotos: 0, keepsVideo: false);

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
                SellerId = _userManager.GetUserId(User)!,
                ReviewerId = reviewerId
            };

            var stored = new List<ListingMedia>();
            try
            {
                // Files first, database second
                await StoreAllAsync(photos, video, checks, stored);

                foreach (var m in stored)
                {
                    m.Listing = listing;
                    _db.MediaFiles.Add(m);
                }

                ApplyUrls(listing, stored);
                _db.Listings.Add(listing);
                await _db.SaveChangesAsync();
            }
            catch
            {
                _media.DeleteFiles(stored);   // the save failed, so don't leave orphan files behind
                throw;
            }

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
                Categories = await GetCategoryItemsAsync(listing.CategoryId),
                ExistingMedia = SortedMedia(listing)
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(MediaRules.MaxRequestBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = MediaRules.MaxRequestBytes)]
        public async Task<IActionResult> Edit(ListingFormViewModel model)
        {
            var listing = await FindMyListingAsync(model.Id);
            if (listing == null) return NotFound();

            if (listing.Status != ListingStatus.NeedsProof)
            {
                TempData["Error"] = "Only listings where the reviewer asked for more proof can be edited.";
                return RedirectToAction(nameof(Index));
            }

            await ValidateFormAsync(model, listing.CategoryId);

            var photos = RealFiles(model.Photos);
            var video = model.Video is { Length: > 0 } ? model.Video : null;

            // Only files that belong to THIS listing can be removed, whatever ids the browser sends.
            // A new video automatically replaces the old one.
            var removeIds = model.RemoveMediaIds.ToHashSet();
            var removed = listing.Media
                .Where(m => removeIds.Contains(m.Id) || (video != null && m.Kind == MediaKind.Video))
                .ToList();

            var keptPhotos = listing.Media.Count(m => m.Kind == MediaKind.Image && !removed.Contains(m));
            var keepsVideo = listing.Media.Any(m => m.Kind == MediaKind.Video && !removed.Contains(m));

            var checks = await ValidateUploadsAsync(model, photos, video, keptPhotos, keepsVideo);

            if (!ModelState.IsValid)
            {
                model.Categories = await GetCategoryItemsAsync(listing.CategoryId);
                model.ExistingMedia = SortedMedia(listing);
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
                    model.ExistingMedia = SortedMedia(listing);
                    return View(model);
                }
                listing.ReviewerId = picked;
            }

            var stored = new List<ListingMedia>();
            try
            {
                await StoreAllAsync(photos, video, checks, stored);

                // What the listing will own after this save (worked out BEFORE we touch the tracked collection)
                var finalMedia = listing.Media.Except(removed).Concat(stored).ToList();

                foreach (var m in stored)
                {
                    m.ListingId = listing.Id;
                    _db.MediaFiles.Add(m);
                }
                _db.MediaFiles.RemoveRange(removed);

                listing.Title = model.Title.Trim();
                listing.CategoryId = newCategoryId;
                listing.Description = model.Description.Trim();
                listing.StartingPrice = model.StartingPrice!.Value;
                listing.DurationHours = model.DurationHours!.Value;
                listing.EvidenceType = model.EvidenceType;
                ApplyUrls(listing, finalMedia);

                listing.Status = ListingStatus.Pending;
                listing.ReviewedAt = null;

                await _db.SaveChangesAsync();
            }
            catch
            {
                _media.DeleteFiles(stored);
                throw;
            }

            _media.DeleteFiles(removed);   // only after the database no longer points at them

            TempData["Success"] = $"\"{listing.Title}\" was resubmitted for review.";
            return RedirectToAction(nameof(Index));
        }

        // ---------- upload helpers ----------

        private static List<IFormFile> RealFiles(IEnumerable<IFormFile>? files)
            => files?.Where(f => f.Length > 0).ToList() ?? new List<IFormFile>();

        private static List<ListingMedia> SortedMedia(Listing listing)
            => listing.Media.OrderBy(m => m.Kind).ThenBy(m => m.UploadedAt).ToList();

        // Adds ModelState errors, and returns the check result for every file
        private async Task<Dictionary<IFormFile, MediaCheck>> ValidateUploadsAsync(
            ListingFormViewModel model, List<IFormFile> photos, IFormFile? video,
            int keptPhotos, bool keepsVideo)
        {
            var checks = new Dictionary<IFormFile, MediaCheck>();

            var total = keptPhotos + photos.Count;
            if (total < 1)
                ModelState.AddModelError(nameof(model.Photos), "Add at least one photo.");
            else if (total > MediaRules.MaxPhotos)
                ModelState.AddModelError(nameof(model.Photos), $"You can have at most {MediaRules.MaxPhotos} photos.");

            foreach (var p in photos)
            {
                var c = await _media.CheckAsync(p, MediaKind.Image);
                checks[p] = c;
                if (!c.Ok) ModelState.AddModelError(nameof(model.Photos), c.Error!);
            }

            if (video == null && !keepsVideo)
            {
                ModelState.AddModelError(nameof(model.Video), "A proof video is required.");
            }

            if (video != null)
            {
                var c = await _media.CheckAsync(video, MediaKind.Video);
                checks[video] = c;
                if (!c.Ok) ModelState.AddModelError(nameof(model.Video), c.Error!);
            }

            return checks;
        }

        private async Task StoreAllAsync(List<IFormFile> photos, IFormFile? video,
            Dictionary<IFormFile, MediaCheck> checks, List<ListingMedia> into)
        {
            var start = DateTime.UtcNow;
            var i = 0;

            foreach (var p in photos)
            {
                var m = await _media.StoreAsync(p, MediaKind.Image, checks[p]);
                m.UploadedAt = start.AddMilliseconds(i++);   // keeps the upload order
                into.Add(m);
            }

            if (video != null)
            {
                var m = await _media.StoreAsync(video, MediaKind.Video, checks[video]);
                m.UploadedAt = start.AddMilliseconds(i++);
                into.Add(m);
            }
        }

        // The listing's cover photo and video URL point at our own media controller
        private static void ApplyUrls(Listing listing, IEnumerable<ListingMedia> media)
        {
            var list = media.ToList();

            var cover = list.Where(m => m.Kind == MediaKind.Image).OrderBy(m => m.UploadedAt).FirstOrDefault();
            var vid = list.FirstOrDefault(m => m.Kind == MediaKind.Video);

            listing.ImageUrl = cover == null ? null : MediaRules.UrlFor(cover.Id);
            listing.VideoUrl = vid == null ? string.Empty : MediaRules.UrlFor(vid.Id);
        }

        // ---------- other helpers ----------

        private async Task<Listing?> FindMyListingAsync(int id)
        {
            var userId = _userManager.GetUserId(User);

            return await _db.Listings
                .Include(l => l.Reviewer)
                .Include(l => l.Category)
                .Include(l => l.Media)
                .FirstOrDefaultAsync(l => l.Id == id && l.SellerId == userId);
        }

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