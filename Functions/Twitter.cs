using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace vxtwitterbot.Functions
{
    /// <summary>The embedserver's answer to "does this tweet have a video or gif?"</summary>
    public class TweetInfo
    {
        [JsonPropertyName("has_video")]
        public bool HasVideo { get; set; }

        [JsonPropertyName("is_gif")]
        public bool IsGif { get; set; }
    }

    public class Twitter
    {
        // Group 1: username.   Group 2: tweet ID.
        private static readonly Regex LinkPattern = new(
            @"^https?://(?:www\.|mobile\.)?(?:x|twitter)\.com/([^/\s]+)/status/(\d+)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>
        /// Returns the improved link, or null when this isn't a tweet, or is one we leave alone:
        /// tweets without video look fine in Discord already.
        /// </summary>
        public static async Task<FixedLink?> FixLinkAsync(string link, HttpClient httpClient, string baseUrl, string embedServerUrl)
        {
            Match match = LinkPattern.Match(link);
            if (!match.Success) return null;

            string username = match.Groups[1].Value;
            string tweetId = match.Groups[2].Value;

            var info = await Links.GetJsonAsync<TweetInfo>(httpClient, $"{embedServerUrl}/check/{username}/{tweetId}");
            if (info == null || !info.HasVideo) return null;

            return new FixedLink
            {
                Url = $"{baseUrl}/{username}/status/{tweetId}",
                PrepareUrl = info.IsGif ? $"{embedServerUrl}/gif/prepare/{tweetId}" : null
            };
        }
    }
}
