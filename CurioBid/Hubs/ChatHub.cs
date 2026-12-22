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

        public static string GroupName(int conversationId) => $"chat-{conversationId}";

        // Called by the browser when a chat page opens
        public async Task Join(int conversationId)
        {
            await EnsureParticipantAsync(conversationId);
            await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(conversationId));
        }

        // Called when the recipient is viewing the room, so the sender's ticks turn blue live
        public async Task MarkRead(int conversationId)
        {
            await EnsureParticipantAsync(conversationId);
            await MarkReadCoreAsync(conversationId, Context.UserIdentifier!);
        }

        private async Task EnsureParticipantAsync(int conversationId)
        {
            var me = Context.UserIdentifier!;

            var allowed = await _db.Conversations.AnyAsync(c =>
                c.Id == conversationId && (c.SellerId == me || c.BuyerId == me));

            if (!allowed) throw new HubException("You are not part of this conversation.");
        }

        internal async Task<int?> MarkReadCoreAsync(int conversationId, string readerId)
        {
            // Every message in this conversation written by the other person is now read
            var upToMessageId = await _db.ChatMessages
                .Where(m => m.ConversationId == conversationId && m.SenderId != readerId)
                .MaxAsync(m => (int?)m.Id);

            if (upToMessageId == null) return null;

            var now = DateTime.UtcNow;
            var updated = await _db.ChatMessages
                .Where(m => m.ConversationId == conversationId &&
                            m.SenderId != readerId &&
                            !m.IsRead)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(m => m.IsRead, true)
                    .SetProperty(m => m.ReadAt, now));

            if (updated > 0)
            {
                await Clients.Group(GroupName(conversationId)).SendAsync("MessagesRead", new
                {
                    conversationId,
                    readerId,
                    upToMessageId = upToMessageId.Value,
                    readAt = now.ToString("o")
                });
            }

            return upToMessageId;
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
                sentAt = message.SentAt.ToString("o"),
                isRead = false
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