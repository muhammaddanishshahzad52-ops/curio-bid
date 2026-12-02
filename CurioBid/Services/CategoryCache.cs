using CurioBid.Data;
using CurioBid.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CurioBid.Services
{
    public interface ICategoryCache
    {
        Task<List<Category>> GetFilterCategoriesAsync();
        void Invalidate();
    }

    // The home page filter changes rarely but is read on every visit, so we keep it in memory for 60 seconds.
    public class CategoryCache : ICategoryCache
    {
        private const string Key = "home-filter-categories";

        private readonly IMemoryCache _cache;
        private readonly ApplicationDbContext _db;

        public CategoryCache(IMemoryCache cache, ApplicationDbContext db)
        {
            _cache = cache;
            _db = db;
        }

        public async Task<List<Category>> GetFilterCategoriesAsync()
        {
            if (_cache.TryGetValue(Key, out List<Category>? cached) && cached != null)
            {
                return cached;
            }

            var now = DateTime.UtcNow;
            var nowOffset = DateTimeOffset.UtcNow;

            var list = await _db.Categories
                .AsNoTracking()
                .Where(c =>
                    (c.IsActive && c.ReviewerLinks.Any(r => r.Reviewer!.LockoutEnd == null || r.Reviewer.LockoutEnd <= nowOffset))
                    || c.Listings.Any(l => l.Status == ListingStatus.Approved && !l.IsClosed && l.AuctionEndsAt > now))
                .OrderBy(c => c.Name)
                .ToListAsync();

            _cache.Set(Key, list, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60)
            });

            return list;
        }

        public void Invalidate() => _cache.Remove(Key);
    }
}