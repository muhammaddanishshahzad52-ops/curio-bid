using CurioBid.Data;
using CurioBid.Models;
using CurioBid.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Hubs
{
    [Authorize(Roles = "User")]
    public class ChatHub : Hub
    {
        private readonly ApplicationDbContext _db;
        private readonly INotificationService _notifier;

        public ChatHub(ApplicationDbContext db, INotificationService notifier)
        {
            _db = db;
            _notifier = notifier;
        }

        private static string GroupName(int conversationId) => $"chat-{conversationId}";

        // Called by the browser when a chat page opens
        public async Task Join(int conversationId)
        {
            var me = Context.UserIdentifier!;

            var allowed = await _db.Conversations.AnyAsync(c =>
                c.Id == conversationId && (c.SellerId == me || c.BuyerId == me));

            if (!allowed) throw new HubException("You are not part of this conversation.");

            await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(conversationId));
        }

        public async Task Send(int conversationId, string text)
        {
            var me = Context.UserIdentifier!;

            text = (text ?? string.Empty).Trim();
            if (text.Length == 0 || text.Length > 1000)
                throw new HubException("A message must be 1 to 1000 characters.");

            // Everything is re-checked on the server: the browser can claim any conversation id
            var convo = await _db.Conversations
                .Include(c => c.Listing)
                .Include(c => c.Seller)
                .Include(c => c.Buyer)
                .FirstOrDefaultAsync(c => c.Id == conversationId && (c.SellerId == me || c.BuyerId == me));

            if (convo == null) throw new HubException("You are not part of this conversation.");

            var message = new ChatMessage
            {
                ConversationId = convo.Id,
                SenderId = me,
                Text = text
            };
            _db.ChatMessages.Add(message);
            await _db.SaveChangesAsync();

            var senderName = me == convo.SellerId ? convo.Seller!.FullName : convo.Buyer!.FullName;

            await Clients.Group(GroupName(convo.Id)).SendAsync("ReceiveMessage", new
            {
                id = message.Id,
                senderId = me,
                senderName,
                text = message.Text,
                sentAt = message.SentAt.ToString("o")
            });

            // Tell the other person, but only once until they read it (no spam)
            var otherId = me == convo.SellerId ? convo.BuyerId : convo.SellerId;
            await _notifier.CreateAsync(
                otherId,
                NotificationType.NewMessage,
                $"New message from {senderName}",
                $"About \"{convo.Listing!.Title}\"",
                $"/Chat/Room/{convo.Id}",
                convo.ListingId,
                skipIfUnreadExists: true);
        }
    }
}