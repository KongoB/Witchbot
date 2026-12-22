using System.Text.RegularExpressions;

namespace embedserver
{
    public static class InstagramHandler
    {
        private const int MaxTextLength = 1000;
        public const int MaxMedia = 10;

        /// <summary>
        /// The page Discord's crawler fetches first. It carries plain OG tags (the fallback embed)
        /// and the activity+json link that switches Discord to the Mastodon-style embed.
        /// </summary>
        public static async Task<IResult> LandingAsync(string kind, string code, InstagramClient instagram, string baseUrl)
        {
            string postUrl = $"https://www.instagram.com/{kind}/{Uri.EscapeDataString(code)}/";

            InstagramPost? post = await instagram.GetPostAsync(code);
            if (post == null)
            {
                // Fail open: send everyone (Discord included) to the real post.
                Console.WriteLine($"Instagram: no data for {code}, redirecting to instagram.com");
                return Results.Redirect(postUrl);
            }

            string username = post.Author?.ScreenName ?? "";
            string title = $"{post.Author?.Name ?? username} (@{username})";
            string stats = StatsText(post);
            string text = (post.Text ?? "").Trim();
            string description = text.Length > 0 ? TextFormat.Truncate(text, 200) : stats;

            string oembedUrl = $"{baseUrl}/oembed" +
                $"?text={Uri.EscapeDataString(stats)}" +
                $"&url={Uri.EscapeDataString(postUrl)}" +
                $"&provider=Instagram";
            string statusUrl = $"{baseUrl}/users/{Uri.EscapeDataString(username)}/statuses/{InstagramId.ToStatusId(code)}";

            // The plain embed can only hold one item, so it gets the first.
            InstagramMedia first = post.Items[0];
            string videoTags = "";
            if (first.IsVideo)
            {
                (int width, int height) = MediaSize.Fit(first.Width, first.Height);
                string videoUrl = H(MediaUrl(baseUrl, code, 1, "mp4"));
                videoTags = $"""
                    <meta property="twitter:card" content="player" />
                            <meta property="og:video" content="{videoUrl}" />
                            <meta property="og:video:secure_url" content="{videoUrl}" />
                            <meta property="og:video:type" content="video/mp4" />
                            <meta property="og:video:width" content="{width}" />
                            <meta property="og:video:height" content="{height}" />
                    """;
            }

            string html = $"""
                <html>
                    <head>
                        <meta name="theme-color" content="#E1306C" />
                        <meta property="og:title" content="{H(title)}" />
                        <meta property="og:description" content="{H(description)}" />
                        <meta property="og:site_name" content="Instagram" />
                        <meta property="og:image" content="{H(MediaUrl(baseUrl, code, 1, "jpg"))}" />
                        <meta property="og:url" content="{H(postUrl)}" />
                        {videoTags}
                        <meta http-equiv="refresh" content="0;url={H(postUrl)}" />
                        <link rel="canonical" href="{H(postUrl)}" />
                        <link rel="alternate" type="application/json+oembed" href="{H(oembedUrl)}" title="{H(title)}" />
                        <link rel="alternate" type="application/activity+json" href="{H(statusUrl)}" />
                        <link rel="icon" sizes="32x32" type="image/png" href="{baseUrl}/icon32.png" />
                    </head>
                </html>
                """;

            return Results.Content(html, "text/html; charset=utf-8");
        }

        /// <summary>The Mastodon-style status JSON Discord asks for after reading the landing page.</summary>
        public static async Task<IResult> StatusAsync(string code, InstagramClient instagram, string baseUrl)
        {
            InstagramPost? post = await instagram.GetPostAsync(code);
            if (post == null) return Results.NotFound("not found");

            string username = post.Author?.ScreenName ?? "";

            return Results.Json(MastodonStatus.Create(
                id: InstagramId.ToStatusId(code)!,
                url: $"https://www.instagram.com/p/{code}/",
                createdUtc: post.CreatedTimestamp,
                content: BuildContent(post),
                media: BuildMedia(post, baseUrl),
                displayName: post.Author?.Name ?? username,
                username: username,
                // Without "www." so the header reads "@name@instagram.com".
                accountUrl: $"https://instagram.com/{username}",
                avatar: post.Author?.AvatarUrl));
        }

        /// <summary>
        /// A photo, or the preview picture of a video. Instagram's own links stop working after a while, so we give
        /// Discord this address, which sends it on to a fresh link whenever it is needed.
        /// </summary>
        public static async Task<IResult> PictureAsync(string code, int number, InstagramClient instagram)
        {
            InstagramPost? post = await instagram.GetPostAsync(code);
            InstagramMedia? item = post?.Items.ElementAtOrDefault(number - 1);

            string? url = item == null ? null : item.IsVideo ? item.ThumbnailUrl : item.Url;
            return InstagramClient.IsInstagramFile(url) ? Results.Redirect(url!) : Results.NotFound("no such media");
        }

        /// <summary>The video itself, served from our own disk so Discord can play it.</summary>
        public static async Task<IResult> VideoAsync(string code, int number, InstagramClient instagram, InstagramVideoService videos)
        {
            InstagramPost? post = await instagram.GetPostAsync(code);
            InstagramMedia? item = post?.Items.ElementAtOrDefault(number - 1);
            if (item == null || !item.IsVideo) return Results.NotFound("no such video");

            string? path = await videos.GetOrCreateAsync(post!, number);
            if (path == null) return Results.Redirect(item.Url!);   // better than nothing: a browser can still play it

            // enableRangeProcessing lets the player ask for parts of the file, which is how playing and seeking work.
            return Results.File(path, "video/mp4", enableRangeProcessing: true);
        }

        private static string MediaUrl(string baseUrl, string code, int number, string extension) =>
            $"{baseUrl}/instagram/media/{code}/{number}.{extension}";

        private static List<object> BuildMedia(InstagramPost post, string baseUrl)
        {
            var media = new List<object>();
            foreach (InstagramMedia item in post.Items.Take(MaxMedia))
            {
                int number = media.Count + 1;
                string picture = MediaUrl(baseUrl, post.Code, number, "jpg");
                string url = item.IsVideo ? MediaUrl(baseUrl, post.Code, number, "mp4") : picture;

                media.Add(MastodonStatus.Attachment(number.ToString(), item.IsVideo ? "video" : "image", url, picture, item.Width, item.Height));
            }
            return media;
        }

        private static string BuildContent(InstagramPost post)
        {
            var parts = new List<string>();

            string text = (post.Text ?? "").Replace("\r\n", "\n").Trim();
            text = Regex.Replace(text, "\n{3,}", "\n\n");
            if (text.Length > 0) parts.Add(H(TextFormat.Truncate(text, MaxTextLength)).Replace("\n", TextFormat.LineBreak));

            string stats = StatsText(post);
            if (post.Items.Count > MaxMedia) stats += $"  🖼️ {MaxMedia} of {post.Items.Count}";
            stats = stats.Trim();
            if (stats.Length > 0) parts.Add($"<b>{H(stats).Replace("  ", "&ensp;")}</b>");

            return string.Join(TextFormat.BlankLine, parts);
        }

        private static string StatsText(InstagramPost post)
        {
            // Authors can hide their like count. It then arrives as 0 or less.
            var parts = new List<string>();
            if (post.Likes > 0) parts.Add($"❤️ {TextFormat.Count(post.Likes.Value)}");
            if (post.Comments > 0) parts.Add($"💬 {TextFormat.Count(post.Comments.Value)}");
            return string.Join("  ", parts);
        }

        private static string H(string s) => TextFormat.Html(s);
    }
}
