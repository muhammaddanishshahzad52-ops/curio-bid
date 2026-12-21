using System.Text;
using CurioBid.Models;
using Microsoft.AspNetCore.Http;

namespace CurioBid.Services
{
    public record MediaCheck(bool Ok, string? Error, string Ext, string ContentType);

    public interface IMediaService
    {
        Task<MediaCheck> CheckAsync(IFormFile file, MediaKind kind);
        Task<ListingMedia> StoreAsync(IFormFile file, MediaKind kind, MediaCheck check);
        void DeleteFiles(IEnumerable<ListingMedia> items);
    }

    public class MediaService : IMediaService
    {
        // Brands that also start with "ftyp" but are photos, not videos
        private static readonly string[] NotVideoBrands = { "heic", "heix", "mif1", "msf1", "avif" };

        private readonly IFileStorage _storage;
        private readonly ILogger<MediaService> _log;

        public MediaService(IFileStorage storage, ILogger<MediaService> log)
        {
            _storage = storage;
            _log = log;
        }

        public async Task<MediaCheck> CheckAsync(IFormFile file, MediaKind kind)
        {
            var name = Cut(Path.GetFileName(file.FileName), 60);
            var max = kind == MediaKind.Image ? MediaRules.MaxPhotoBytes : MediaRules.MaxVideoBytes;
            var allowed = kind == MediaKind.Image ? "a JPG, PNG or WebP photo" : "an MP4 or WebM video";

            if (file.Length == 0) return Fail($"\"{name}\" is empty.");
            if (file.Length > max) return Fail($"\"{name}\" is too large. The limit is {max / 1048576} MB.");

            // Read the first bytes and decide the type ourselves
            var head = new byte[16];
            int read;
            await using (var s = file.OpenReadStream())
            {
                read = await s.ReadAtLeastAsync(head, 12, throwOnEndOfStream: false);
            }

            var sniffed = Sniff(head, read);
            if (sniffed == null || sniffed.Value.Kind != kind)
                return Fail($"\"{name}\" is not {allowed}.");

            return new MediaCheck(true, null, sniffed.Value.Ext, sniffed.Value.ContentType);
        }

        public async Task<ListingMedia> StoreAsync(IFormFile file, MediaKind kind, MediaCheck check)
        {
            var id = Guid.NewGuid();
            var storedName = $"{id:N}{check.Ext}";

            await using (var s = file.OpenReadStream())
            {
                await _storage.SaveAsync(storedName, s);
            }

            return new ListingMedia
            {
                Id = id,
                Kind = kind,
                StoredName = storedName,
                OriginalName = Cut(Path.GetFileName(file.FileName), 120),
                ContentType = check.ContentType,
                SizeBytes = file.Length
            };
        }

        public void DeleteFiles(IEnumerable<ListingMedia> items)
        {
            foreach (var m in items)
            {
                try { _storage.Delete(m.StoredName); }
                catch (Exception ex) { _log.LogWarning(ex, "Could not delete file {Name}", m.StoredName); }
            }
        }

        // ---------- helpers ----------

        private static (MediaKind Kind, string Ext, string ContentType)? Sniff(byte[] h, int n)
        {
            if (n >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF)
                return (MediaKind.Image, ".jpg", "image/jpeg");

            if (n >= 8 && h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47 &&
                h[4] == 0x0D && h[5] == 0x0A && h[6] == 0x1A && h[7] == 0x0A)
                return (MediaKind.Image, ".png", "image/png");

            if (n >= 12 && Ascii(h, 0) == "RIFF" && Ascii(h, 8) == "WEBP")
                return (MediaKind.Image, ".webp", "image/webp");

            if (n >= 12 && Ascii(h, 4) == "ftyp" && !NotVideoBrands.Contains(Ascii(h, 8)))
                return (MediaKind.Video, ".mp4", "video/mp4");

            if (n >= 4 && h[0] == 0x1A && h[1] == 0x45 && h[2] == 0xDF && h[3] == 0xA3)
                return (MediaKind.Video, ".webm", "video/webm");

            return null;
        }

        private static string Ascii(byte[] h, int start) => Encoding.ASCII.GetString(h, start, 4);

        private static MediaCheck Fail(string message) => new(false, message, "", "");

        private static string Cut(string text, int max)
            => text.Length <= max ? text : text[..max];
    }
}