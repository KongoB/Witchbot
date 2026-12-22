using System.Collections.Concurrent;

namespace embedserver
{
    /// <summary>
    /// Reels didn't play in Discord when we only redirected to Instagram's file, so we download the video once
    /// and serve it ourselves. The folder is only a cache: any file can be deleted at any time and will simply be
    /// downloaded again the next time someone asks for it.
    /// </summary>
    public class InstagramVideoService
    {
        private const long MaxVideoBytes = 200L * 1024 * 1024;                 // 200 MB per video
        private const long MaxCacheBytes = 10L * 1024 * 1024 * 1024;           // 10 GB in total
        private static readonly TimeSpan DownloadTimeout = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromMinutes(2);

        private readonly string _dir = Path.Combine(Path.GetTempPath(), "instagramvideos");
        private readonly HttpClient _http = new() { Timeout = Timeout.InfiniteTimeSpan };   // DownloadTimeout does this job
        private readonly SemaphoreSlim _slots = new(3);                        // at most 3 downloads at once
        private readonly ConcurrentDictionary<string, Lazy<Task<bool>>> _inFlight = new();
        private readonly ConcurrentDictionary<string, DateTime> _failedUntil = new();

        public InstagramVideoService()
        {
            Directory.CreateDirectory(_dir);
            _http.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (compatible; Witchbot/1.0)");
        }

        private string PathFor(InstagramPost post, int number) => Path.Combine(_dir, $"{post.Code}_{number}.mp4");

        /// <summary>True when the post has a video that isn't on disk yet, so the bot should wait for it.</summary>
        public bool NeedsDownload(InstagramPost post) => VideoNumbers(post).Any(n => !File.Exists(PathFor(post, n)));

        /// <summary>Downloads every video in the post. True when all of them are ready.</summary>
        public async Task<bool> PrepareAsync(InstagramPost post)
        {
            string?[] paths = await Task.WhenAll(VideoNumbers(post).Select(n => GetOrCreateAsync(post, n)));
            return paths.All(path => path != null);
        }

        // Numbers count from 1, like in the links. Only the items we actually show.
        private static IEnumerable<int> VideoNumbers(InstagramPost post) =>
            Enumerable.Range(1, Math.Min(post.Items.Count, InstagramHandler.MaxMedia)).Where(n => post.Items[n - 1].IsVideo);

        /// <summary>
        /// Returns the path of the video, downloading it first if needed. Returns null when that failed (never throws).
        /// If several requests ask for the same video at once, they all wait for the same single download.
        /// </summary>
        public async Task<string?> GetOrCreateAsync(InstagramPost post, int number)
        {
            string path = PathFor(post, number);
            if (File.Exists(path))
            {
                FileCache.Touch(path);
                return path;
            }

            string key = $"{post.Code}_{number}";
            if (_failedUntil.TryGetValue(key, out DateTime until) && until > DateTime.UtcNow) return null;

            Lazy<Task<bool>> download = _inFlight.GetOrAdd(key,
                _ => new Lazy<Task<bool>>(() => DownloadAsync(key, post.Items[number - 1].Url!, path)));
            bool ok;
            try
            {
                ok = await download.Value;
            }
            finally
            {
                _inFlight.TryRemove(key, out _);
            }

            if (ok) _failedUntil.TryRemove(key, out _);
            else _failedUntil[key] = DateTime.UtcNow + RetryAfterFailure;
            return ok ? path : null;
        }

        private async Task<bool> DownloadAsync(string key, string url, string path)
        {
            // Write to a temporary name first, so a half-finished file is never served.
            string tmp = Path.Combine(_dir, $"{key}.{Guid.NewGuid():N}.tmp.mp4");

            await _slots.WaitAsync();
            try
            {
                using var timeout = new CancellationTokenSource(DownloadTimeout);
                using var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);

                string contentType = response.Content.Headers.ContentType?.MediaType ?? "";
                if (!response.IsSuccessStatusCode || (!contentType.StartsWith("video/") && contentType != "application/octet-stream"))
                {
                    Console.WriteLine($"Instagram video {key}: got {(int)response.StatusCode} {contentType}");
                    return false;
                }

                long total = 0;
                await using (var source = await response.Content.ReadAsStreamAsync(timeout.Token))
                await using (var file = File.Create(tmp))
                {
                    var buffer = new byte[81920];
                    int read;
                    while ((read = await source.ReadAsync(buffer, timeout.Token)) > 0)
                    {
                        total += read;
                        if (total > MaxVideoBytes)
                        {
                            Console.WriteLine($"Instagram video {key}: larger than {MaxVideoBytes / (1024 * 1024)} MB, skipped");
                            return false;
                        }
                        await file.WriteAsync(buffer.AsMemory(0, read), timeout.Token);
                    }
                }
                if (total == 0) return false;

                File.Move(tmp, path, overwrite: true);
                Console.WriteLine($"Instagram video {key}: downloaded {total / (1024.0 * 1024):0.0} MB");
                FileCache.Trim(_dir, "*.mp4", MaxCacheBytes, "Instagram video");
                return true;
            }
            catch (Exception e)
            {
                Console.WriteLine($"Instagram video {key}: {e.GetType().Name}: {e.Message}");
                return false;
            }
            finally
            {
                _slots.Release();
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }
    }
}
