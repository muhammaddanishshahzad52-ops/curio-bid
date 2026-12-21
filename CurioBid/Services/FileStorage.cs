namespace CurioBid.Services
{
    public interface IFileStorage
    {
        Task SaveAsync(string storedName, Stream content, CancellationToken ct = default);
        Stream OpenRead(string storedName);
        bool Exists(string storedName);
        void Delete(string storedName);
    }

    // Files live in a folder OUTSIDE wwwroot, so nobody can reach them by guessing a URL.
    // Everything is served through MediaController, which checks permissions first.
    public class LocalFileStorage : IFileStorage
    {
        private readonly string _root;

        public LocalFileStorage(IConfiguration config, IWebHostEnvironment env)
        {
            var configured = config["Uploads:Path"];

            _root = string.IsNullOrWhiteSpace(configured)
                ? Path.Combine(env.ContentRootPath, "App_Data", "uploads")
                : configured;

            Directory.CreateDirectory(_root);
        }

        private string PathFor(string storedName)
        {
            // Refuse anything that could climb out of the folder
            if (string.IsNullOrWhiteSpace(storedName) ||
                storedName != Path.GetFileName(storedName) ||
                storedName.Contains(".."))
            {
                throw new ArgumentException("Invalid file name.", nameof(storedName));
            }

            return Path.Combine(_root, storedName);
        }

        public async Task SaveAsync(string storedName, Stream content, CancellationToken ct = default)
        {
            var path = PathFor(storedName);

            try
            {
                await using var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write,
                    FileShare.None, 81920, FileOptions.Asynchronous);
                await content.CopyToAsync(target, ct);
            }
            catch
            {
                if (File.Exists(path)) File.Delete(path);   // never leave a half-written file
                throw;
            }
        }

        public Stream OpenRead(string storedName)
            => new FileStream(PathFor(storedName), FileMode.Open, FileAccess.Read, FileShare.Read,
                81920, FileOptions.Asynchronous | FileOptions.SequentialScan);

        public bool Exists(string storedName) => File.Exists(PathFor(storedName));

        public void Delete(string storedName)
        {
            var path = PathFor(storedName);
            if (File.Exists(path)) File.Delete(path);
        }
    }
}