namespace CurioBid.Models
{
    public class Category
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;

        // false = hidden: sellers can't submit new items here, live auctions keep running
        public bool IsActive { get; set; } = true;

        public ICollection<ReviewerCategory> ReviewerLinks { get; set; } = new List<ReviewerCategory>();
        public ICollection<Listing> Listings { get; set; } = new List<Listing>();
    }

    // Join table: which reviewers handle which categories (many-to-many)
    public class ReviewerCategory
    {
        public int CategoryId { get; set; }
        public Category? Category { get; set; }

        public string ReviewerId { get; set; } = string.Empty;
        public ApplicationUser? Reviewer { get; set; }
    }
}