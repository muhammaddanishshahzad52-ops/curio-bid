namespace CurioBid.Models
{
    public class HomeIndexViewModel
    {
        public List<AuctionCardViewModel> Auctions { get; set; } = new();
        public List<Category> FilterCategories { get; set; } = new();
    }
}