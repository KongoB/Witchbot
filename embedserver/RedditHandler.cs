using System.Text.RegularExpressions;

namespace embedserver
{
    public static class RedditHandler
    {
        private const string DefaultAvatar = "https://www.redditstatic.com/avatars/defaults/v2/avatar_default_1.png";
        private const int MaxBodyLength = 1000;
        private const int MaxImages = 10;

        /// <summary>
        /// The page Discord's crawler fetches first. It carries plain OG tags (the fallback embed)
        /// and the activity+json link that switches Discord to the Mastodon-style embed.
        /// </summary>
        public static async Task<IResult> LandingAsync(string postId, RedditClient reddit, RedditVideoService videos, string baseUrl)
        {
            RedditPost? post = await reddit.GetPostAsync(postId);
            string? statusId = post == null ? null : RedditId.ToStatusId(post.Id);

            if (post == null || statusId == null)
            {
                // Fail open: send everyone (Discord included) to the real post, so Reddit's own embed shows.
                Console.WriteLine($"Reddit: no data for {postId}, redirecting to reddit.com");
                return Results.Redirect($"https://www.reddit.com/comments/{Uri.EscapeDataString(postId)}");
            }

            // Start joining video and sound now, in the background, so the file is ready (or nearly)
            // by the time Discord asks for it. "_ =" means: start it, don't wait for it.
            if (RedditVideoService.NeedsMerge(post)) _ = videos.GetOrCreateAsync(post);

            string description = post.Text.Length > 0 ? TextFormat.Truncate(post.Text, 200) : StatsText(post);
            string image = post.Images.Count > 0 ? post.Images[0].Url : post.ThumbnailUrl ?? DefaultAvatar;

            string oembedUrl = $"{baseUrl}/oembed" +
                $"?text={Uri.EscapeDataString(StatsText(post))}" +
                $"&url={Uri.EscapeDataString(post.Permalink)}" +
                $"&provider=Reddit";
            string statusUrl = $"{baseUrl}/users/{Uri.EscapeDataString(post.Author)}/statuses/{statusId}";

            string html = $"""
                <html>
                    <head>
                        <meta property="theme-color" content="#FF4500" />
                        <meta name="theme-color" content="#FF4500" />
                        <meta property="og:title" content="{H(post.Title)}" />
                        <meta property="og:description" content="{H(description)}" />
                        <meta property="og:site_name" content="{H("Reddit")}" />
                        <meta property="og:image" content="{H(image)}" />
                        <meta property="twitter:image" content="0" />
                        <meta property="og:url" content="{H(post.Permalink)}" />
                        <meta http-equiv="refresh" content="0;url={H(post.Permalink)}" />
                        <link rel="canonical" href="{H(post.Permalink)}" />
                        <link rel="alternate" type="application/json+oembed" href="{H(oembedUrl)}" title="{H(post.Subreddit)}" />
                        <link rel="alternate" type="application/activity+json" href="{H(statusUrl)}" />
                        <link rel="icon" sizes="32x32" type="image/png" href="{baseUrl}/icon32.png" />
                    </head>
                </html>
                """;

            return Results.Content(html, "text/html");
        }

        /// <summary>The Mastodon-style status JSON Discord asks for after reading the landing page.</summary>
        public static async Task<IResult> StatusAsync(string postId, RedditClient reddit, string baseUrl)
        {
            RedditPost? post = await reddit.GetPostAsync(postId);
            string? statusId = post == null ? null : RedditId.ToStatusId(post.Id);
            if (post == null || statusId == null) return Results.NotFound("not found");

            // Without "www." so the header reads "@r/sub@reddit.com"; reddit.com redirects to www anyway.
            string accountUrl = post.Permalink.Replace("https://www.reddit.com", "https://reddit.com");

            return Results.Json(MastodonStatus.Create(
                id: statusId,
                url: post.Permalink,
                createdUtc: post.CreatedUtc,
                content: BuildContent(post),
                media: BuildMedia(post, baseUrl),
                displayName: $"u/{post.Author}",
                username: post.Subreddit + " ",
                accountUrl: accountUrl,
                avatar: DefaultAvatar));
        }

        /// <summary>Title in bold, then whatever applies to this post, then the stats line.</summary>
        private static string BuildContent(RedditPost post)
        {
            var parts = new List<string> { $"<b>{H(post.Title)}</b>" };

            if (post.CrosspostFrom != null)
                parts.Add($"<i>Crossposted from {H(post.CrosspostFrom)}</i>");

            if (post.Type == RedditPostType.Removed)
                parts.Add("<i>This post was removed.</i>");

            if (post.LinkUrl != null)
                parts.Add($"<a href=\"{H(post.LinkUrl)}\">{H(TextFormat.Truncate(post.LinkUrl, 80))}</a>");

            string body = FormatBody(post.Text);
            if (body.Length > 0) parts.Add(body);

            parts.Add($"<b>{H(StatsText(post)).Replace("  ", "&ensp;")}</b>");

            return string.Join(TextFormat.BlankLine, parts);
        }

        /// <summary>
        /// The pictures or video under the text. A video with sound points at our own /reddit/video route,
        /// which serves the merged file; silent videos and gifs point straight at Reddit's file.
        /// </summary>
        private static List<object> BuildMedia(RedditPost post, string baseUrl)
        {
            var media = new List<object>();

            if (post.Video != null && post.Video.FallbackUrl.Length > 0)
            {
                string videoUrl = RedditVideoService.NeedsMerge(post)
                    ? $"{baseUrl}/reddit/video/{post.Id}.mp4"
                    : post.Video.FallbackUrl;

                media.Add(MastodonStatus.Attachment("1", "video", videoUrl, post.ThumbnailUrl, post.Video.Width, post.Video.Height));
                return media;
            }

            int number = 0;
            foreach (RedditImage image in post.Images.Take(MaxImages))
            {
                number++;
                media.Add(MastodonStatus.Attachment(number.ToString(), "image", image.Url, image.Url, image.Width, image.Height));
            }

            return media;
        }

        private static string FormatBody(string text)
        {
            string t = text.Replace("\r\n", "\n").Replace("&#x200B;", "").Trim();
            if (t.Length == 0) return "";

            t = Regex.Replace(t, "\n{3,}", "\n\n");
            t = TextFormat.Truncate(t, MaxBodyLength);

            // Encode first so nothing in the post can inject HTML. Everything after this only adds our own tags.
            t = H(t);

            // Reddit posts are written in Markdown. Convert the common parts to the HTML Discord understands.
            t = Regex.Replace(t, @"\\([_*\[\]()~#.!+-])", "$1");                                 // \_  ->  _
            t = Regex.Replace(t, @"\[([^\]\n]+)\]\((https?://[^\s)]+)\)", "<a href=\"$2\">$1</a>");   // [text](url)
            t = Regex.Replace(t, @"(?<![""'>=/\w])https?://[^\s<]+", m => $"<a href=\"{m.Value}\">{m.Value}</a>"); // bare url
            t = Regex.Replace(t, @"\*\*(?!\s)(.+?)(?<!\s)\*\*", "<b>$1</b>");                         // **bold**
            t = Regex.Replace(t, @"(?<![*\w])\*(?![\s*])(.+?)(?<![\s*])\*(?![*\w])", "<i>$1</i>");     // *italic*

            return t.Replace("\n", TextFormat.LineBreak);
        }

        private static string StatsText(RedditPost post)
        {
            string stats = $"⬆️ {TextFormat.Count(post.Upvotes)}";
            if (post.Comments > 0) stats += $"  💬 {TextFormat.Count(post.Comments)}";
            return stats;
        }

        private static string H(string s) => TextFormat.Html(s);
    }
}
