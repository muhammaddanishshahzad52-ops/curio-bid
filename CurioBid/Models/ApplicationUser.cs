using Microsoft.AspNetCore.Identity;
namespace CurioBid.Models
{
    public class ApplicationUser:IdentityUser
    {
        public string FullName { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Soft-delete: accounts with listings, bids or chats are deactivated and anonymized.
        public bool IsDeleted { get; set; }
        public DateTime? DeletedAt { get; set; }
    }
}
