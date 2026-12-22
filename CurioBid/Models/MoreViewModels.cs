using System.ComponentModel.DataAnnotations;

namespace CurioBid.Models
{
    public class NotificationBellViewModel
    {
        public int UnreadCount { get; set; }
        public List<Notification> Latest { get; set; } = new();
    }

    public class RecentItemViewModel
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public decimal Price { get; set; }
    }

    public class MyBidRowViewModel
    {
        public int ListingId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public decimal MyHighest { get; set; }
        public decimal CurrentBid { get; set; }
        public bool IsHighBidder { get; set; }
        public bool IsClosed { get; set; }
        public DateTime EndsAt { get; set; }

        public string Status => IsClosed
            ? (IsHighBidder ? "Won" : "Lost")
            : (IsHighBidder ? "Leading" : "Outbid");
    }

    public class ChatListItemViewModel
    {
        public int ConversationId { get; set; }
        public int ListingId { get; set; }
        public string ListingTitle { get; set; } = string.Empty;
        public string OtherName { get; set; } = string.Empty;
        public bool IAmSeller { get; set; }
        public string? LastText { get; set; }
        public DateTime? LastAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime SortAt => LastAt ?? CreatedAt;
    }

    public class ChatMessageViewModel
    {
        public int Id { get; set; }
        public string SenderId { get; set; } = string.Empty;
        public string SenderName { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
        public DateTime SentAt { get; set; }   // UTC
        public bool IsRead { get; set; }
    }

    public class ChatRoomViewModel
    {
        public int ConversationId { get; set; }
        public int ListingId { get; set; }
        public string ListingTitle { get; set; } = string.Empty;
        public string OtherName { get; set; } = string.Empty;
        public bool IAmSeller { get; set; }
        public string MyId { get; set; } = string.Empty;
        public List<ChatMessageViewModel> Messages { get; set; } = new();
    }

    public class ProfileViewModel
    {
        [Required(ErrorMessage = "Full name is required.")]
        [StringLength(100)]
        [Display(Name = "Full Name")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Phone number is required.")]
        [Phone(ErrorMessage = "Enter a valid phone number.")]
        [Display(Name = "Phone Number")]
        public string PhoneNumber { get; set; } = string.Empty;

        // Display only. Changing the email would also change the login name.
        public string Email { get; set; } = string.Empty;
    }

    public class ChangePasswordViewModel
    {
        [Required(ErrorMessage = "Enter your current password.")]
        [DataType(DataType.Password)]
        [Display(Name = "Current Password")]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Enter a new password.")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Password must be at least 6 characters.")]
        [DataType(DataType.Password)]
        [Display(Name = "New Password")]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please confirm the new password.")]
        [DataType(DataType.Password)]
        [Compare("NewPassword", ErrorMessage = "Passwords do not match.")]
        [Display(Name = "Confirm New Password")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}