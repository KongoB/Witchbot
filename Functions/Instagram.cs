using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace vxtwitterbot.Functions
{
    /// <summary>The embedserver's answer to "can you read this Instagram post?"</summary>
    public class InstagramInfo
    {
        [JsonPropertyName("ok")]
        public bool Ok { get; set; }

        [JsonPropertyName("needs_download")]
        public bool NeedsDownload { get; set; }
    }

    public class Instagram
    {
        // Group 1: p, reel, reels or tv.   Group 2: the post's code.
        // The username in front is optional. "share" links look the same but hold a different kind of code, so skip them.
        private static readonly Regex LinkPattern = new(
            @"^https?://(?:www\.)?instagram\.com/(?!share/)(?:[\w.]+/)?(p|reels?|tv)/([A-Za-z0-9_-]+)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>Returns the improved link, or null when this isn't an Instagram post or it can't be read.</summary>
        public static async Task<FixedLink?> FixLinkAsync(string link, HttpClient httpClient, string baseUrl, string embedServerUrl)
        {
            Match match = LinkPattern.Match(link);
            if (!match.Success) return null;

            string kind = match.Groups[1].Value.StartsWith("reel", StringComparison.OrdinalIgnoreCase) ? "reel" : "p";
            string code = match.Groups[2].Value;

            var info = await Links.GetJsonAsync<InstagramInfo>(httpClient, $"{embedServerUrl}/instagram/info/{code}");
            if (info == null || !info.Ok) return null;

            return new FixedLink
            {
                Url = $"{baseUrl}/{kind}/{code}",
                PrepareUrl = info.NeedsDownload ? $"{embedServerUrl}/instagram/prepare/{code}" : null
            };
        }
    }
}
