using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace vxtwitterbot.Functions
{
    /// <summary>The embedserver's answer to "what does this tweet have in it?"</summary>
    public class TweetInfo
    {
        [JsonPropertyName("has_video")]
        public bool HasVideo { get; set; }

        [JsonPropertyName("is_gif")]
        public bool IsGif { get; set; }

        [JsonPropertyName("has_photo")]
        public bool HasPhoto { get; set; }

        [JsonPropertyName("has_quote")]
        public bool HasQuote { get; set; }

        [JsonPropertyName("is_translated")]
        public bool IsTranslated { get; set; }
    }

    public class Twitter
    {
        // Group 1: username.   Group 2: tweet ID.
        private static readonly Regex LinkPattern = new(
            @"^https?://(?:www\.|mobile\.)?(?:x|twitter)\.com/([^/\s]+)/status/(\d+)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // Two letters at the end of the link ask for a translation: ".../status/123/en".
        // It also works after the extra bits X adds when you copy a link: ".../status/123?s=20/en".
        private static readonly Regex LanguagePattern = new(@"/([a-z]{2})/?(?:\?|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>
        /// Returns the improved link, or null when this isn't a tweet, or is one we leave alone:
        /// tweets without video look fine in Discord already. With fromCommand, tweets with pictures
        /// or a quoted tweet count too.
        /// When someone adds a language to the link, we embed the translation no matter what the tweet has in it.
        /// </summary>
        public static async Task<FixedLink?> FixLinkAsync(string link, HttpClient httpClient, string baseUrl, string embedServerUrl, bool fromCommand)
        {
            Match match = LinkPattern.Match(link);
            if (!match.Success) return null;

            string username = match.Groups[1].Value;
            string tweetId = match.Groups[2].Value;

            Match languageMatch = LanguagePattern.Match(link, match.Length);
            string language = languageMatch.Success ? languageMatch.Groups[1].Value.ToLowerInvariant() : "";

            var info = await Links.GetJsonAsync<TweetInfo>(httpClient, $"{embedServerUrl}/check/{username}/{tweetId}?language={language}");
            if (info == null || !(info.IsTranslated || info.HasVideo || fromCommand && (info.HasPhoto || info.HasQuote))) return null;

            return new FixedLink
            {
                // No translation (it's already in that language, say)? Then link the normal version.
                Url = $"{baseUrl}/{username}/status/{tweetId}" + (info.IsTranslated ? $"/{language}" : ""),
                PrepareUrl = info.IsGif ? $"{embedServerUrl}/gif/prepare/{tweetId}" : null
            };
        }
    }
}
