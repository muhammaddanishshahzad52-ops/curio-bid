using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CurioBid.Models
{
    public class ListingFormViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Title is required.")]
        [StringLength(150)]
        [Display(Name = "Item Title")]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = "Choose a category.")]
        [Display(Name = "Category")]
        public int? CategoryId { get; set; }

        [Required(ErrorMessage = "Starting price is required.")]
        [Range(typeof(decimal), "10", "1000000", ErrorMessage = "Price must be between $10 and $1,000,000.")]
        [Display(Name = "Starting Price (USD)")]
        public decimal? StartingPrice { get; set; }

        [Required(ErrorMessage = "Choose how long the auction runs.")]
        [Range(1, 168, ErrorMessage = "Duration must be between 1 and 168 hours (7 days).")]
        [Display(Name = "Auction Duration (hours)")]
        public int? DurationHours { get; set; } = 24;

        [Required(ErrorMessage = "Choose the evidence type.")]
        [Display(Name = "Evidence Video Type")]
        public string EvidenceType { get; set; } = string.Empty;

        [Required(ErrorMessage = "A video proof link is required.")]
        [Url(ErrorMessage = "Enter a full link starting with http:// or https://")]
        [Display(Name = "Video Proof Link")]
        public string VideoUrl { get; set; } = string.Empty;

        [Url(ErrorMessage = "Enter a full link starting with http:// or https://")]
        [Display(Name = "Photo Link (optional)")]
        public string? ImageUrl { get; set; }

        [Required(ErrorMessage = "Description is required.")]
        [StringLength(2000, MinimumLength = 20, ErrorMessage = "Description must be 20 to 2000 characters.")]
        [Display(Name = "Description & Authenticity Details")]
        public string Description { get; set; } = string.Empty;

        // Only used to draw the dropdown, never posted back
        [ValidateNever]
        public List<SelectListItem> Categories { get; set; } = new();
    }

    public class ReviewDecisionViewModel
    {
        public int ListingId { get; set; }

        [Required]
        public string Decision { get; set; } = string.Empty;   // approve | reject | needsproof

        [StringLength(500)]
        public string? Note { get; set; }
    }

    public class ReviewerQueueViewModel
    {
        public List<Listing> Pending { get; set; } = new();
        public List<Listing> Reviewed { get; set; } = new();
    }
}