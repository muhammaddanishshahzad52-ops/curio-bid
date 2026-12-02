using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace CurioBid.Hubs
{
    // The server pushes to it with Clients.User(userId). Browsers only listen.
    [Authorize]
    public class NotificationHub : Hub
    {
    }
}