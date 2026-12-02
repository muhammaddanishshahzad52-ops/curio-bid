using System.Security.Claims;
using CurioBid.Models;
using CurioBid.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.ViewComponents
{
    public class NotificationBellViewComponent : ViewComponent
    {
        private readonly IRepository<Notification> _repo;

        public NotificationBellViewComponent(IRepository<Notification> repo)
        {
            _repo = repo;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            var me = UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (me == null) return Content(string.Empty);

            var unread = await _repo.CountAsync(n => n.UserId == me && !n.IsRead);

            var latest = await _repo.QueryNoTracking()
                .Where(n => n.UserId == me)
                .OrderByDescending(n => n.CreatedAt)
                .Take(6)
                .ToListAsync();

            return View(new NotificationBellViewModel { UnreadCount = unread, Latest = latest });
        }
    }
}