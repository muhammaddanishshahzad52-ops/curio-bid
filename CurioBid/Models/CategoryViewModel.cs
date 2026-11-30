using System.ComponentModel.DataAnnotations;

namespace CurioBid.Models
{
    public class CategoryFormViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Category name is required.")]
        [StringLength(60, MinimumLength = 2, ErrorMessage = "Name must be 2 to 60 characters.")]
        [Display(Name = "Category Name")]
        public string Name { get; set; } = string.Empty;
    }

    public class CategoryRowViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public int ReviewerCount { get; set; }     // not suspended
        public int OpenQueue { get; set; }         // Pending + NeedsProof
        public int LiveAuctions { get; set; }
        public int TotalListings { get; set; }
    }

    public class ReviewerOptionViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public bool IsSuspended { get; set; }
        public bool IsSelected { get; set; }
    }

    public class CategoryReviewersViewModel
    {
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public List<ReviewerOptionViewModel> Reviewers { get; set; } = new();
    }
}