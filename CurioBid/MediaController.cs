using System.Security.Claims;
using CurioBid.Data;
using CurioBid.Models;
using CurioBid.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Controllers
{
    public class MediaController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IFileStorage _storage;

        public MediaController(ApplicationDbContext db, IFileStorage storage)
        {
            _db = db;
            _storage = storage;
        }

        [HttpGet]
        public async Task<IActionResult> Get(Guid id)
        {
            var m = await _db.MediaFiles
                .AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new
                {
                    x.StoredName,
                    x.ContentType,
                    Status = x.Listing!.Status,
                    x.Listing.SellerId,
                    x.Listing.ReviewerId
                })
                .FirstOrDefaultAsync();

            if (m == null) return NotFound();

            var me = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var isPublic = m.Status == ListingStatus.Approved;

            // Approved listings are public. Everything else: the seller, the assigned reviewer, or an admin.
            var allowed = isPublic
                || (me != null && (m.SellerId == me || m.ReviewerId == me))
                || User.IsInRole("Admin");

            // 404 instead of 403, so the address doesn't even confirm that the file exists
            if (!allowed || !_storage.Exists(m.StoredName)) return NotFound();

            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers.CacheControl = isPublic ? "public, max-age=604800" : "private, no-cache";

            // enableRangeProcessing lets the browser seek inside a video without downloading all of it
            return File(_storage.OpenRead(m.StoredName), m.ContentType, enableRangeProcessing: true);
        }
    }
}