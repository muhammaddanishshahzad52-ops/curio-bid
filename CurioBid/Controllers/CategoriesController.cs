using CurioBid.Data;
using CurioBid.Models;
using CurioBid.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Controllers
{
    [Authorize(Roles = "Admin")]
    public class CategoriesController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ICategoryCache _categoryCache;
        public CategoriesController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, ICategoryCache categoryCache)
        {
            _db = db;
            _userManager = userManager;
            _categoryCache = categoryCache;
        }

        // ---------- LIST ----------

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var rows = await RowsQuery().OrderBy(r => r.Name).ToListAsync();
            return View(rows);
        }

        // ---------- CREATE ----------

        [HttpGet]
        public IActionResult Create() => View(new CategoryFormViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CategoryFormViewModel model)
        {
            var name = model.Name?.Trim() ?? string.Empty;

            if (name.Length > 0 && await _db.Categories.AnyAsync(c => c.Name == name))
            {
                ModelState.AddModelError(nameof(model.Name), "A category with this name already exists.");
            }

            if (!ModelState.IsValid) return View(model);

            _db.Categories.Add(new Category { Name = name });
            await _db.SaveChangesAsync();
            _categoryCache.Invalidate();

            TempData["Success"] = $"Category \"{name}\" was created. Assign at least one reviewer so sellers can use it.";
            return RedirectToAction(nameof(Index));
        }

        // ---------- RENAME ----------

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var category = await _db.Categories.FindAsync(id);
            if (category == null) return NotFound();

            return View(new CategoryFormViewModel { Id = category.Id, Name = category.Name });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(CategoryFormViewModel model)
        {
            var category = await _db.Categories.FindAsync(model.Id);
            if (category == null) return NotFound();

            var name = model.Name?.Trim() ?? string.Empty;

            if (name.Length > 0 && await _db.Categories.AnyAsync(c => c.Name == name && c.Id != model.Id))
            {
                ModelState.AddModelError(nameof(model.Name), "A category with this name already exists.");
            }

            if (!ModelState.IsValid) return View(model);

            category.Name = name;
            await _db.SaveChangesAsync();
            _categoryCache.Invalidate();

            TempData["Success"] = "Category renamed.";
            return RedirectToAction(nameof(Index));
        }

        // ---------- HIDE / SHOW ----------

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            var category = await _db.Categories.FindAsync(id);
            if (category == null) return NotFound();

            category.IsActive = !category.IsActive;
            await _db.SaveChangesAsync();
            _categoryCache.Invalidate();

            TempData["Success"] = category.IsActive
                ? $"\"{category.Name}\" is visible to sellers again."
                : $"\"{category.Name}\" is hidden. Sellers can't submit new items, and items already in the queue continue as normal.";

            return RedirectToAction(nameof(Index));
        }

        // ---------- ASSIGN REVIEWERS ----------

        [HttpGet]
        public async Task<IActionResult> Reviewers(int id)
        {
            var category = await _db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
            if (category == null) return NotFound();

            var selected = await _db.ReviewerCategories
                .Where(rc => rc.CategoryId == id)
                .Select(rc => rc.ReviewerId)
                .ToListAsync();

            var reviewers = await _userManager.GetUsersInRoleAsync("Reviewer");

            var model = new CategoryReviewersViewModel
            {
                CategoryId = category.Id,
                CategoryName = category.Name
            };

            foreach (var r in reviewers.OrderBy(r => r.FullName))
            {
                model.Reviewers.Add(new ReviewerOptionViewModel
                {
                    Id = r.Id,
                    FullName = r.FullName,
                    Email = r.Email ?? string.Empty,
                    IsSuspended = await _userManager.IsLockedOutAsync(r),
                    IsSelected = selected.Contains(r.Id)
                });
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reviewers(int id, string[]? selectedIds)
        {
            var category = await _db.Categories
                .Include(c => c.ReviewerLinks)
                .FirstOrDefaultAsync(c => c.Id == id);
            if (category == null) return NotFound();

            // Only accounts that really are reviewers can be assigned
            var validIds = (await _userManager.GetUsersInRoleAsync("Reviewer"))
                .Select(u => u.Id)
                .ToHashSet();

            var wanted = (selectedIds ?? Array.Empty<string>())
                .Where(validIds.Contains)
                .ToHashSet();

            var existing = category.ReviewerLinks.Select(l => l.ReviewerId).ToHashSet();

            foreach (var link in category.ReviewerLinks.Where(l => !wanted.Contains(l.ReviewerId)).ToList())
            {
                _db.ReviewerCategories.Remove(link);
            }

            foreach (var reviewerId in wanted.Where(w => !existing.Contains(w)))
            {
                _db.ReviewerCategories.Add(new ReviewerCategory
                {
                    CategoryId = id,
                    ReviewerId = reviewerId
                });
            }

            await _db.SaveChangesAsync();
            _categoryCache.Invalidate();

            if (wanted.Count == 0 && category.IsActive)
            {
                TempData["Error"] = $"\"{category.Name}\" now has no reviewers, so sellers can't see it until you assign one.";
            }
            else
            {
                TempData["Success"] = $"Reviewers for \"{category.Name}\" were updated.";
            }

            return RedirectToAction(nameof(Index));
        }

        // ---------- DELETE ----------

        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var row = await RowsQuery().FirstOrDefaultAsync(r => r.Id == id);
            if (row == null) return NotFound();

            return View(row);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var category = await _db.Categories.FindAsync(id);
            if (category == null) return NotFound();

            if (await _db.Listings.AnyAsync(l => l.CategoryId == id))
            {
                TempData["Error"] = "This category has listings on record and cannot be deleted. Hide it instead.";
                return RedirectToAction(nameof(Index));
            }

            _db.Categories.Remove(category);   // its reviewer links are removed with it
            await _db.SaveChangesAsync();
            _categoryCache.Invalidate();

            TempData["Success"] = $"Category \"{category.Name}\" was deleted.";
            return RedirectToAction(nameof(Index));
        }

        // ---------- helper ----------

        private IQueryable<CategoryRowViewModel> RowsQuery()
        {
            var now = DateTime.UtcNow;
            var nowOffset = DateTimeOffset.UtcNow;

            return _db.Categories
                .AsNoTracking()
                .Select(c => new CategoryRowViewModel
                {
                    Id = c.Id,
                    Name = c.Name,
                    IsActive = c.IsActive,
                    ReviewerCount = c.ReviewerLinks.Count(r => r.Reviewer!.LockoutEnd == null || r.Reviewer.LockoutEnd <= nowOffset),
                    OpenQueue = c.Listings.Count(l => l.Status == ListingStatus.Pending || l.Status == ListingStatus.NeedsProof),
                    LiveAuctions = c.Listings.Count(l => l.Status == ListingStatus.Approved && l.AuctionEndsAt > now),
                    TotalListings = c.Listings.Count()
                });
        }
    }
}