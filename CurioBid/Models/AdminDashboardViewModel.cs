namespace CurioBid.Models
{
    public class AdminDashboardViewModel
    {
        public int TotalUsers { get; set; }
        public int ActiveAuctions { get; set; }
        public int PendingReviews { get; set; }
        public int ActiveCategories { get; set; }
        public decimal TotalEscrowHeld { get; set; }

        public List<AdminUserSummary> RecentUsers { get; set; } = new();
        public List<AdminListingSummary> RecentListings { get; set; } = new();
    }

    public class AdminUserSummary
    {
        public string Id { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public bool IsSuspended { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class AdminListingSummary
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public ListingStatus Status { get; set; }
        public decimal DisplayPrice { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
