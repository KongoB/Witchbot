using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;

namespace embedserver
{
    // The parts we use of FxEmbed's answer: { code, status: { text, author, media: { all: [...] } } }
    public class InstagramResponse
    {
        [JsonPropertyName("code")]
        public int Code { get; set; }

        [JsonPropertyName("status")]
        public InstagramPost? Post { get; set; }
    }

    public class InstagramPost
    {
        [JsonIgnore]
        public string Code { get; set; } = "";   // the short code from the link, filled in by us

        [JsonPropertyName("url")]
        public string? Url { get; set; }

        [JsonPropertyName("text")]
        public string? Text { get; set; }

        [JsonPropertyName("created_timestamp")]
        public long CreatedTimestamp { get; set; }

        [JsonPropertyName("likes")]
        public int? Likes { get; set; }

        [JsonPropertyName("replies")]
        public int? Comments { get; set; }

        [JsonPropertyName("author")]
        public Author? Author { get; set; }

        [JsonPropertyName("media")]
        public InstagramMediaList? Media { get; set; }

        /// <summary>Every photo and video, in order. Empty rather than null when there are none.</summary>
        [JsonIgnore]
        public List<InstagramMedia> Items => Media?.All ?? new List<InstagramMedia>();
    }

    public class InstagramMediaList
    {
        [JsonPropertyName("all")]
        public List<InstagramMedia>? All { get; set; }
    }

    public class InstagramMedia
    {
        [JsonPropertyName("type")]
        public string? Type { get; set; }   // "photo" or "video"

        [JsonPropertyName("url")]
        public string? Url { get; set; }

        [JsonPropertyName("thumbnail_url")]
        public string? ThumbnailUrl { get; set; }

        [JsonPropertyName("width")]
        public int Width { get; set; }

        [JsonPropertyName("height")]
        public int Height { get; set; }

        [JsonIgnore]
        public bool IsVideo => Type == "video";
    }

    /// <summary>
    /// Gets Instagram posts from FxInstagram (67instagram.com), made by the same people as FxTwitter.
    /// Its address isn't in their public documentation, so it may change: set "Instagram:ApiUrl" to override it.
    /// </summary>
    public class InstagramClient
    {
        private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };
        private readonly MemoryCache _cache;
        private readonly string _apiUrl;

        public InstagramClient(string? apiUrl, MemoryCache cache)
        {
            _cache = cache;
            _apiUrl = string.IsNullOrWhiteSpace(apiUrl) ? "https://67instagram.com/api" : apiUrl.TrimEnd('/');
            _http.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (compatible; Witchbot/1.0)");
        }

        /// <summary>Returns the post, or null when it can't be fetched or has nothing to show (never throws).</summary>
        public async Task<InstagramPost?> GetPostAsync(string code)
        {
            if (InstagramId.ToStatusId(code) == null) return null;   // not a valid code

            string key = $"instagram:{code}";
            if (_cache.TryGetValue(key, out InstagramPost? cached)) return cached;

            InstagramPost? post = null;
            try
            {
                post = await FetchAsync(code);
            }
            catch (Exception e)
            {
                Console.WriteLine($"Instagram: fetch failed for {code}: {e.GetType().Name}: {e.Message}");
            }

            // Failures are cached too (briefly) so a broken link isn't retried on every request.
            _cache.Set(key, post, post != null ? TimeSpan.FromMinutes(30) : TimeSpan.FromSeconds(60));
            return post;
        }

        private async Task<InstagramPost?> FetchAsync(string code)
        {
            using var response = await _http.GetAsync($"{_apiUrl}/{code}");
            string contentType = response.Content.Headers.ContentType?.MediaType ?? "";
            if (!response.IsSuccessStatusCode || !contentType.Contains("json"))
            {
                Console.WriteLine($"Instagram: {(int)response.StatusCode} {contentType} for {code}");
                return null;
            }

            var data = JsonSerializer.Deserialize<InstagramResponse>(await response.Content.ReadAsStringAsync());

            // The HTTP status can be 200 even when the post wasn't found; "code" holds the real result.
            if (data?.Post == null || data.Code != 200)
            {
                Console.WriteLine($"Instagram: no post for {code} (private, deleted, or blocked? code {data?.Code})");
                return null;
            }

            InstagramPost post = data.Post;
            post.Code = code;
            post.Media?.All?.RemoveAll(m => !IsInstagramFile(m.Url));
            if (post.Items.Count == 0)
            {
                Console.WriteLine($"Instagram: {code} has no photos or videos we can use");
                return null;
            }

            return post;
        }

        /// <summary>
        /// We forward visitors to these links, so only trust Instagram's own file servers.
        /// </summary>
        public static bool IsInstagramFile(string? url)
        {
            return Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && uri.Scheme == "https"
                && (uri.Host.EndsWith(".cdninstagram.com") || uri.Host.EndsWith(".fbcdn.net"));
        }
    }
}
