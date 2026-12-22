using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace vxtwitterbot.Functions
{
    /// <summary>The embedserver's answer to "what is this Reddit post?"</summary>
    public class RedditInfo
    {
        [JsonPropertyName("ok")]
        public bool Ok { get; set; }

        [JsonPropertyName("id")]
        public string Id { get; set; } = "";

        [JsonPropertyName("nsfw")]
        public bool Nsfw { get; set; }

        [JsonPropertyName("needs_merge")]
        public bool NeedsMerge { get; set; }
    }

    public class Reddit
    {
        // Group 1: the whole path, reused as-is on our own domain.
        // Group 2: post ID (normal links).   Groups 3 + 4: subreddit and code (share links).
        // Group 5: post ID (short redd.it links). i.redd.it and v.redd.it are media files, so they don't match.
        private static readonly Regex LinkPattern = new(
            @"^https?://(?:(?:www\.|new\.|old\.)?reddit\.com(/(?:r|u|user)/[\w-]+/comments/(\w+)(?:/[^\s?#|<>()]*)?|/r/([\w-]+)/s/(\w+))|redd\.it/(\w+))",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>Returns the improved link, or null when this isn't a Reddit post or the embedserver can't read it.</summary>
        public static async Task<FixedLink?> FixLinkAsync(string link, HttpClient httpClient, string baseUrl, string embedServerUrl)
        {
            Match match = LinkPattern.Match(link);
            if (!match.Success) return null;

            bool isShortLink = match.Groups[5].Success;
            string postId = isShortLink ? match.Groups[5].Value : match.Groups[2].Value;
            string path = isShortLink ? $"/comments/{postId}" : match.Groups[1].Value;

            bool isShareLink = match.Groups[4].Success;
            string infoUrl = isShareLink
                ? $"{embedServerUrl}/reddit/info/share/{match.Groups[3].Value}/{match.Groups[4].Value}"
                : $"{embedServerUrl}/reddit/info/{postId}";

            var info = await Links.GetJsonAsync<RedditInfo>(httpClient, infoUrl);
            if (info == null || !info.Ok) return null;

            return new FixedLink
            {
                Url = baseUrl + path,
                Nsfw = info.Nsfw,
                PrepareUrl = info.NeedsMerge ? $"{embedServerUrl}/reddit/prepare/{info.Id}" : null
            };
        }
    }
}
