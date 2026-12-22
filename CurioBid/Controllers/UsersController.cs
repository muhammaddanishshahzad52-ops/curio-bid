using CurioBid.Data;
using CurioBid.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Controllers
{
    [Authorize(Roles = "Admin")]
    public class UsersController : Controller
    {
        private static readonly string[] AllowedRoles = { "User", "Reviewer", "Admin" };
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _db;

        public UsersController(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
        {
            _userManager = userManager;
            _db = db;
        }

        // ---------- READ: list users ----------
        [HttpGet]
        public async Task<IActionResult> Index(string? search)
        {
            var query = _userManager.Users.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(u => u.Email!.Contains(search) || u.FullName.Contains(search));
            }

            var users = await query.OrderByDescending(u => u.CreatedAt).ToListAsync();
            var list = new List<UserListItemViewModel>();

            foreach (var user in users)
            {
                list.Add(await ToListItemAsync(user));
            }

            ViewData["Search"] = search;

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return PartialView("_UserListPartial", list);
            }

            return View(list);
        }

        // ---------- READ: user details ----------
        [HttpGet]
        public async Task<IActionResult> Details(string? id)
        {
            if (string.IsNullOrEmpty(id)) return NotFound();

            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            return View(await ToListItemAsync(user));
        }

        // ---------- CREATE ----------
        [HttpGet]
        public IActionResult Create()
        {
            return View(new CreateUserViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateUserViewModel model)
        {
            if (!AllowedRoles.Contains(model.Role))
            {
                ModelState.AddModelError(nameof(model.Role), "Invalid role.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = new ApplicationUser
            {
                UserName = model.Email,
                Email = model.Email,
                FullName = model.FullName,
                PhoneNumber = model.PhoneNumber,
                EmailConfirmed = true
            };

            var result = await _userManager.CreateAsync(user, model.Password);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return View(model);
            }

            var roleResult = await _userManager.AddToRoleAsync(user, model.Role);
            if (!roleResult.Succeeded)
            {
                foreach (var error in roleResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return View(model);
            }

            TempData["Success"] = $"User {user.Email} was created as {model.Role}.";
            return RedirectToAction(nameof(Index));
        }

        // ---------- EDIT ----------
        [HttpGet]
        public async Task<IActionResult> Edit(string? id)
        {
            if (string.IsNullOrEmpty(id)) return NotFound();

            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            var roles = await _userManager.GetRolesAsync(user);
            var model = new EditUserViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                PhoneNumber = user.PhoneNumber,
                Role = roles.FirstOrDefault() ?? "User",
                IsSuspended = await _userManager.IsLockedOutAsync(user)
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(EditUserViewModel model)
        {
            if (!AllowedRoles.Contains(model.Role))
            {
                ModelState.AddModelError(nameof(model.Role), "Invalid role.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _userManager.FindByIdAsync(model.Id);
            if (user == null) return NotFound();

            if (user.IsDeleted)
            {
                TempData["Error"] = "Deactivated accounts cannot be edited.";
                return RedirectToAction(nameof(Index));
            }

            var currentRoles = await _userManager.GetRolesAsync(user);

            // Prevent an admin from suspending themselves or removing their own Admin role.
            if (user.Id == _userManager.GetUserId(User) &&
                (model.IsSuspended || model.Role != "Admin"))
            {
                ModelState.AddModelError(string.Empty,
                    "You cannot suspend your own account or remove your own Admin role.");
                return View(model);
            }

            // Reviewer safety checks happen before changes are saved.
            var wasReviewer = currentRoles.Contains("Reviewer");
            var leavingReviewerRole = wasReviewer && model.Role != "Reviewer";
            var beingSuspended = wasReviewer && model.IsSuspended && !await _userManager.IsLockedOutAsync(user);

            if (leavingReviewerRole)
            {
                var blocker = await ReviewerRemovalBlockerAsync(user.Id);
                if (blocker != null)
                {
                    ModelState.AddModelError(string.Empty, blocker);
                    return View(model);
                }
            }
            else if (beingSuspended)
            {
                var open = await OpenQueueCountAsync(user.Id);
                if (open > 0)
                {
                    ModelState.AddModelError(string.Empty,
                        $"This reviewer still has {open} listing(s) waiting. Wait until the queue is empty before suspending.");
                    return View(model);
                }
            }

            // 1. Update profile information (email is also the username).
            user.FullName = model.FullName;
            user.Email = model.Email;
            user.UserName = model.Email;
            user.PhoneNumber = model.PhoneNumber;

            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                foreach (var error in updateResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return View(model);
            }

            // 2. Each account is intended to have exactly one role.
            if (currentRoles.Count != 1 || currentRoles[0] != model.Role)
            {
                var removeRolesResult = await _userManager.RemoveFromRolesAsync(user, currentRoles);
                if (!removeRolesResult.Succeeded)
                {
                    foreach (var error in removeRolesResult.Errors)
                    {
                        ModelState.AddModelError(string.Empty, error.Description);
                    }
                    return View(model);
                }

                var addRoleResult = await _userManager.AddToRoleAsync(user, model.Role);
                if (!addRoleResult.Succeeded)
                {
                    foreach (var error in addRoleResult.Errors)
                    {
                        ModelState.AddModelError(string.Empty, error.Description);
                    }
                    return View(model);
                }
            }

            // Remove category assignments when the account is no longer a reviewer.
            if (leavingReviewerRole)
            {
                var assignments = _db.ReviewerCategories.Where(rc => rc.ReviewerId == user.Id);
                _db.ReviewerCategories.RemoveRange(assignments);
                await _db.SaveChangesAsync();
            }

            // 3. Suspension means locked out indefinitely.
            if (model.IsSuspended)
            {
                await _userManager.SetLockoutEnabledAsync(user, true);
                await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
            }
            else
            {
                await _userManager.SetLockoutEndDateAsync(user, null);
                await _userManager.ResetAccessFailedCountAsync(user);
            }

            await _userManager.UpdateSecurityStampAsync(user);

            TempData["Success"] = $"User {user.Email} was updated.";
            return RedirectToAction(nameof(Index));
        }

        // ---------- DELETE ----------
        [HttpGet]
        public async Task<IActionResult> Delete(string? id)
        {
            if (string.IsNullOrEmpty(id)) return NotFound();

            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            return View(await ToListItemAsync(user));
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            if (user.Id == _userManager.GetUserId(User))
            {
                TempData["Error"] = "You cannot delete your own account.";
                return RedirectToAction(nameof(Index));
            }

            if (user.IsDeleted)
            {
                TempData["Error"] = "This account is already deactivated.";
                return RedirectToAction(nameof(Index));
            }

            // Reviewers must have no active category assignments and no pending queue items.
            if (await _userManager.IsInRoleAsync(user, "Reviewer"))
            {
                var blocker = await ReviewerRemovalBlockerAsync(id);
                if (blocker != null)
                {
                    TempData["Error"] = blocker;
                    return RedirectToAction(nameof(Index));
                }
            }

            // Remove reviewer-category links before deleting/deactivating the account.
            var assignments = await _db.ReviewerCategories.Where(rc => rc.ReviewerId == id).ToListAsync();
            if (assignments.Count > 0)
            {
                _db.ReviewerCategories.RemoveRange(assignments);
                await _db.SaveChangesAsync();
            }

            // Accounts with financial or conversation history are kept (soft-deleted) so
            // listings, bids and chat history keep their referential integrity.
            if (await HasHistoryAsync(id))
            {
                await DeactivateAsync(user,
                    "This user has activity on record, so the account was deactivated and anonymized instead of deleted.");
                return RedirectToAction(nameof(Index));
            }

            var result = await _userManager.DeleteAsync(user);

            if (result.Succeeded)
            {
                TempData["Success"] = $"User {user.Email} was deleted.";
                return RedirectToAction(nameof(Index));
            }

            // Safety net: if a database constraint still blocks the delete, deactivate instead of returning 500.
            var fresh = await _userManager.FindByIdAsync(id);
            if (fresh != null)
            {
                await DeactivateAsync(fresh,
                    "The user has records linked to the account, so it was deactivated and anonymized instead of deleted.");
            }
            else
            {
                TempData["Error"] = "The user could not be deleted.";
            }

            return RedirectToAction(nameof(Index));
        }

        private async Task<bool> HasHistoryAsync(string userId) =>
            await _db.Listings.AnyAsync(l => l.SellerId == userId || l.HighBidderId == userId || l.ReviewerId == userId) ||
            await _db.Bids.AnyAsync(b => b.BidderId == userId) ||
            await _db.Notifications.AnyAsync(n => n.UserId == userId) ||
            await _db.Conversations.AnyAsync(c => c.SellerId == userId || c.BuyerId == userId) ||
            await _db.ChatMessages.AnyAsync(m => m.SenderId == userId);

        // Soft delete: keep the row and its history, block login and remove personal details.
        private async Task DeactivateAsync(ApplicationUser user, string message)
        {
            user.IsDeleted = true;
            user.DeletedAt = DateTime.UtcNow;
            user.FullName = "Deleted user";
            user.Email = $"deleted-{user.Id}@deleted.invalid";
            user.UserName = user.Email;
            user.PhoneNumber = null;
            user.EmailConfirmed = false;

            await _userManager.UpdateAsync(user);
            await _userManager.SetLockoutEnabledAsync(user, true);
            await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
            await _userManager.ResetAccessFailedCountAsync(user);
            await _userManager.UpdateSecurityStampAsync(user);

            TempData["Success"] = message;
        }

        // ---------- REVIEWER HELPERS ----------

        private Task<int> OpenQueueCountAsync(string reviewerId) =>
            _db.Listings.CountAsync(l => l.ReviewerId == reviewerId &&
                (l.Status == ListingStatus.Pending || l.Status == ListingStatus.NeedsProof));

        // Returns the reason a reviewer cannot be removed yet, or null if removal is allowed.
        private async Task<string?> ReviewerRemovalBlockerAsync(string reviewerId)
        {
            var activeCategories = await _db.ReviewerCategories
                .Where(rc => rc.ReviewerId == reviewerId && rc.Category!.IsActive)
                .Select(rc => rc.Category!.Name)
                .ToListAsync();

            if (activeCategories.Count > 0)
            {
                return "This reviewer is still assigned to active categories (" +
                       string.Join(", ", activeCategories) +
                       "). Hide those categories first.";
            }

            var open = await OpenQueueCountAsync(reviewerId);
            if (open > 0)
            {
                return $"This reviewer still has {open} listing(s) waiting. Wait until the queue is empty.";
            }

            return null;
        }

        // ---------- VIEW MODEL MAPPING ----------

        private async Task<UserListItemViewModel> ToListItemAsync(ApplicationUser user)
        {
            var roles = await _userManager.GetRolesAsync(user);

            return new UserListItemViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                PhoneNumber = user.PhoneNumber ?? string.Empty,
                Role = roles.FirstOrDefault() ?? "None",
                IsSuspended = await _userManager.IsLockedOutAsync(user),
                IsDeleted = user.IsDeleted,
                CreatedAt = user.CreatedAt
            };
        }
    }
}
