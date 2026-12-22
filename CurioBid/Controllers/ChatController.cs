using System.Security.Claims;
using CurioBid.Data;
using CurioBid.Hubs;
using CurioBid.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Controllers
{
    [Authorize(Roles = "User")]
    public class ChatController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IHubContext<ChatHub> _chatHub;

        public ChatController(ApplicationDbContext db, IHubContext<ChatHub> chatHub)
        {
            _db = db;
            _chatHub = chatHub;
        }

        private string Me => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        // All my conversations
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var me = Me;

            var rows = await _db.Conversations
                .AsNoTracking()
                .Where(c => c.SellerId == me || c.BuyerId == me)
                .Select(c => new ChatListItemViewModel
                {
                    ConversationId = c.Id,
                    ListingId = c.ListingId,
                    ListingTitle = c.Listing!.Title,
                    OtherName = c.SellerId == me ? c.Buyer!.FullName : c.Seller!.FullName,
                    IAmSeller = c.SellerId == me,
                    LastText = c.Messages.OrderByDescending(m => m.SentAt).Select(m => m.Text).FirstOrDefault(),
                    LastAt = c.Messages.OrderByDescending(m => m.SentAt).Select(m => (DateTime?)m.SentAt).FirstOrDefault(),
                    CreatedAt = c.CreatedAt
                })
                .ToListAsync();

            return View(rows.OrderByDescending(r => r.SortAt).ToList());
        }

        // "Chat with seller / winner" buttons point here, using the LISTING id
        [HttpGet]
        public async Task<IActionResult> Open(int id)
        {
            var me = Me;

            var conversationId = await _db.Conversations
                .Where(c => c.ListingId == id && (c.SellerId == me || c.BuyerId == me))
                .Select(c => (int?)c.Id)
                .FirstOrDefaultAsync();

            if (conversationId == null)
            {
                TempData["Error"] = "The chat isn't ready yet. The auction is still being finalized, so try again in a moment.";
                return RedirectToAction("Index", "Notifications");
            }

            // Opening the chat counts as reading the "you won / item sold" notification
            var link = $"/Chat/Open/{id}";
            await _db.Notifications
                .Where(n => n.UserId == me && !n.IsRead && n.LinkUrl == link)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));

            return RedirectToAction(nameof(Room), new { id = conversationId.Value });
        }

        [HttpGet]
        public async Task<IActionResult> Room(int id)
        {
            var me = Me;

            var convo = await _db.Conversations
                .AsNoTracking()
                .Include(c => c.Listing)
                .Include(c => c.Seller)
                .Include(c => c.Buyer)
                .FirstOrDefaultAsync(c => c.Id == id && (c.SellerId == me || c.BuyerId == me));

            if (convo == null) return NotFound();

            // Opening the room marks the other person's messages as read (persists the ticks)
            var upToMessageId = await _db.ChatMessages
                .Where(m => m.ConversationId == id && m.SenderId != me)
                .MaxAsync(m => (int?)m.Id);

            if (upToMessageId != null)
            {
                var now = DateTime.UtcNow;
                var updated = await _db.ChatMessages
                    .Where(m => m.ConversationId == id && m.SenderId != me && !m.IsRead)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(m => m.IsRead, true)
                        .SetProperty(m => m.ReadAt, now));

                if (updated > 0)
                {
                    await _chatHub.Clients.Group(ChatHub.GroupName(id)).SendAsync("MessagesRead", new
                    {
                        conversationId = id,
                        readerId = me,
                        upToMessageId = upToMessageId.Value,
                        readAt = now.ToString("o")
                    });
                }
            }

            var messages = await _db.ChatMessages
                .AsNoTracking()
                .Where(m => m.ConversationId == id)
                .OrderByDescending(m => m.SentAt).ThenByDescending(m => m.Id)
                .Take(200)
                .Select(m => new { m.Id, m.SenderId, Name = m.Sender!.FullName, m.Text, m.SentAt, m.IsRead })
                .ToListAsync();
            messages.Reverse();

            // Reading the chat clears its "new message" notification
            var link = $"/Chat/Room/{id}";
            await _db.Notifications
                .Where(n => n.UserId == me && !n.IsRead && n.LinkUrl == link)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));

            var iAmSeller = convo.SellerId == me;

            return View(new ChatRoomViewModel
            {
                ConversationId = convo.Id,
                ListingId = convo.ListingId,
                ListingTitle = convo.Listing!.Title,
                OtherName = iAmSeller ? convo.Buyer!.FullName : convo.Seller!.FullName,
                IAmSeller = iAmSeller,
                MyId = me,
                Messages = messages.Select(m => new ChatMessageViewModel
                {
                    Id = m.Id,
                    SenderId = m.SenderId,
                    SenderName = m.Name,
                    Text = m.Text,
                    SentAt = DateTime.SpecifyKind(m.SentAt, DateTimeKind.Utc),
                    IsRead = m.IsRead
                }).ToList()
            });
        }
    }
}