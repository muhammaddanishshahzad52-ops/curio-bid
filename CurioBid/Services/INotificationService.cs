using CurioBid.Hubs;
using CurioBid.Models;
using CurioBid.Repositories;
using Microsoft.AspNetCore.SignalR;

namespace CurioBid.Services
{
    public interface INotificationService
    {
        // Adds to the context WITHOUT saving (used when saving together with other changes)
        Notification Stage(string userId, NotificationType type, string title, string message,
                           string? linkUrl = null, int? listingId = null);

        // Saves, then pushes live. Returns null when skipped as a duplicate.
        Task<Notification?> CreateAsync(string userId, NotificationType type, string title, string message,
                                        string? linkUrl = null, int? listingId = null,
                                        bool skipIfUnreadExists = false);

        // Live push only. Call it AFTER the database save succeeded.
        Task PushAsync(IEnumerable<Notification> notifications);
    }

    public class NotificationService : INotificationService
    {
        private readonly IRepository<Notification> _repo;
        private readonly IHubContext<NotificationHub> _hub;
        private readonly ILogger<NotificationService> _log;

        public NotificationService(
            IRepository<Notification> repo,
            IHubContext<NotificationHub> hub,
            ILogger<NotificationService> log)
        {
            _repo = repo;
            _hub = hub;
            _log = log;
        }

        public Notification Stage(string userId, NotificationType type, string title, string message,
                                  string? linkUrl = null, int? listingId = null)
        {
            var n = new Notification
            {
                UserId = userId,
                Type = type,
                Title = Cut(title, 150),
                Message = Cut(message, 500),
                LinkUrl = linkUrl,
                ListingId = listingId
            };
            _repo.Add(n);
            return n;
        }

        public async Task<Notification?> CreateAsync(string userId, NotificationType type, string title, string message,
                                                     string? linkUrl = null, int? listingId = null,
                                                     bool skipIfUnreadExists = false)
        {
            if (skipIfUnreadExists &&
                await _repo.AnyAsync(x => x.UserId == userId && !x.IsRead && x.Type == type && x.LinkUrl == linkUrl))
            {
                return null;
            }

            var n = Stage(userId, type, title, message, linkUrl, listingId);
            await _repo.SaveAsync();
            await PushAsync(new[] { n });
            return n;
        }

        public async Task PushAsync(IEnumerable<Notification> notifications)
        {
            foreach (var n in notifications)
            {
                try
                {
                    await _hub.Clients.User(n.UserId).SendAsync("ReceiveNotification", new
                    {
                        id = n.Id,
                        title = n.Title,
                        message = n.Message,
                        link = n.LinkUrl
                    });
                }
                catch (Exception ex)
                {
                    // The notification is already saved. A failed live push must never break the request.
                    _log.LogWarning(ex, "Live push failed for notification {Id}", n.Id);
                }
            }
        }

        private static string Cut(string text, int max)
            => text.Length <= max ? text : text[..(max - 1)] + "…";
    }
}