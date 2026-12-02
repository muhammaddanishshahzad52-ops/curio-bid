using System.Security.Claims;
using CurioBid.Models;
using CurioBid.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Controllers
{
    [Authorize]
    public class NotificationsController : Controller
    {
        private readonly IRepository<Notification> _repo;

        public NotificationsController(IRepository<Notification> repo)
        {
            _repo = repo;
        }

        private string Me => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var me = Me;

            var list = await _repo.QueryNoTracking()
                .Where(n => n.UserId == me)
                .OrderByDescending(n => n.CreatedAt)
                .Take(100)
                .ToListAsync();

            return View(list);
        }

        // Marks one notification as read, then goes to the page it points at
        [HttpGet]
        public async Task<IActionResult> Open(int id)
        {
            var me = Me;
            var n = await _repo.Query().FirstOrDefaultAsync(x => x.Id == id && x.UserId == me);
            if (n == null) return NotFound();

            if (!n.IsRead)
            {
                n.IsRead = true;
                await _repo.SaveAsync();
            }

            if (!string.IsNullOrEmpty(n.LinkUrl) && Url.IsLocalUrl(n.LinkUrl))
            {
                return LocalRedirect(n.LinkUrl);
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAllRead()
        {
            var me = Me;

            await _repo.Query()
                .Where(n => n.UserId == me && !n.IsRead)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));

            var back = Request.Headers.Referer.ToString();
            if (!string.IsNullOrEmpty(back) && Url.IsLocalUrl(new Uri(back).PathAndQuery))
            {
                return LocalRedirect(new Uri(back).PathAndQuery);
            }

            return RedirectToAction(nameof(Index));
        }

        // AJAX: the page script calls this when a live notification arrives, to refresh the bell
        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Bell()
        {
            if (Request.Headers["X-Requested-With"] != "XMLHttpRequest")
            {
                return RedirectToAction(nameof(Index));
            }

            return ViewComponent("NotificationBell");
        }
    }
}