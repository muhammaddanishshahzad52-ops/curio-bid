namespace CurioBid.Models
{
    public enum MediaKind
    {
        Image,
        Video
    }

    public class ListingMedia
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public int ListingId { get; set; }
        public Listing? Listing { get; set; }

        public MediaKind Kind { get; set; }
        public string StoredName { get; set; } = string.Empty;     // {guid}.jpg  (never the user's name)
        public string OriginalName { get; set; } = string.Empty;   // display only
        public string ContentType { get; set; } = string.Empty;    // decided by us, from the file signature
        public long SizeBytes { get; set; }
        public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    }

    public static class MediaRules
    {
        public const int MaxPhotos = 6;
        public const long MaxPhotoBytes = 5L * 1024 * 1024;
        public const long MaxVideoBytes = 100L * 1024 * 1024;
        public const long MaxRequestBytes = 150L * 1024 * 1024;   // 6 x 5 MB + 100 MB + form fields, with headroom

        public static string UrlFor(Guid id) => "/Media/Get/" + id;
    }
}