using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;

namespace embedserver
{

    public class TweetHandler
    {
        public static async Task<IResult> HandleAsync(string username, string tweetId, HttpClient httpClient, MemoryCache cache, string baseUrl, string language = "")
        {
            FxTwitterResponse? tweetData = await FetchTweetAsync(username, tweetId, httpClient, cache, language);

            if (tweetData == null)
            {
                System.Console.WriteLine("Twitter post data not found");
                return Results.NotFound("not found");
            }

            var videos = tweetData.Tweet == null ? null : MediaSource(tweetData.Tweet).Media?.Videos;

            //Handle videos
            if (videos != null && videos.Any())
            {
                System.Console.WriteLine($"Video found, servicing embed for {username} and {tweetId}");

                if (videos.Any(v => v.Type == "gif"))
                    _ = EnsureAllGifsAsync(tweetId, httpClient, cache);

                // The plain (fallback) embed can only hold one video, so it gets the first.
                // The Mastodon-style embed shows all of them, see BuildMedia.
                string videoUrl = BestVideoUrl(videos[0]);

                string thumbnailUrl = videos[0].ThumbnailUrl ?? "";
                string authorName = tweetData.Tweet?.Author?.Name ?? "Unknown user";
                string tweetText = tweetData.Tweet == null ? "" : PlainText(tweetData.Tweet);
                string avatarUrl = tweetData.Tweet?.Author?.AvatarUrl ?? "";
                string screenName = tweetData.Tweet?.Author?.ScreenName ?? "";
                int width = videos[0].Width;
                int height = videos[0].Height;
                int replies = tweetData.Tweet?.Replies ?? 0;
                int retweets = tweetData.Tweet?.Retweets ?? 0;
                int likes = tweetData.Tweet?.Likes ?? 0;
                int views = tweetData.Tweet?.Views ?? 0;

                string statusUrl = $"https://x.com/{screenName}/status/{tweetId}";
                string authorLine = $"{authorName} (@{screenName})";

                var statsParts = new List<string>();
                if (replies > 0) statsParts.Add($"💬 {TextFormat.Count(replies)}");
                if (retweets > 0) statsParts.Add($"🔁 {TextFormat.Count(retweets)}");
                if (likes > 0) statsParts.Add($"❤️ {TextFormat.Count(likes)}");
                if (views > 0) statsParts.Add($"👁️ {TextFormat.Count(views)}");
                string statsText = string.Join("  ", statsParts);

                string oembedText = tweetText.Trim().Length > 0 ? TextFormat.Truncate(tweetText, 255) : statsText;
                string provider = (tweetText.Trim().Length > 0 && statsText.Length > 0) ? statsText : "";

                string oembedUrl = $"{baseUrl}/oembed" +
                     $"?text={Uri.EscapeDataString(oembedText)}" +
                    $"&status={Uri.EscapeDataString(tweetId)}" +
                    $"&author={Uri.EscapeDataString(screenName)}" +
                    (provider.Length > 0 ? $"&provider={Uri.EscapeDataString(provider)}" : "");

                string thumbnailUrlH = System.Net.WebUtility.HtmlEncode(thumbnailUrl);
                string authorNameH = System.Net.WebUtility.HtmlEncode(authorName);
                string avatarUrlH = System.Net.WebUtility.HtmlEncode(avatarUrl);
                string videoUrlH = System.Net.WebUtility.HtmlEncode(videoUrl);
                string oembedUrlH = System.Net.WebUtility.HtmlEncode(oembedUrl);
                string ogTitleH = System.Net.WebUtility.HtmlEncode($"{authorName} (@{screenName})");
                string tweetTextH = System.Net.WebUtility.HtmlEncode(tweetText);


                string html = $"""
                    <html>
                        <head>
                                <meta property="twitter:card" content="player" />
                                <meta property="theme-color" content="#0011ff" />
                                <meta name="theme-color" content="#0011ff" />
                                <meta property="twitter:player:width" content="{width}" />
                                <meta property="twitter:player:height" content="{height}" />
                                <meta property="twitter:player:stream" content="{videoUrlH}" />
                                <meta property="twitter:player:stream:content_type" content="video/mp4" />
                                <meta property="twitter:image" content="0" />
                                <meta property="og:video" content="{videoUrlH}" />
                                <meta property="og:video:secure_url" content="{videoUrlH}" />
                                <meta property="og:video:width" content="{width}" />
                                <meta property="og:video:height" content="{height}" />
                                <meta property="og:video:type" content="video/mp4" />
                                <meta property="og:title" content="{ogTitleH}" />
                                <meta property="og:description" content="{tweetTextH}" />
                                <meta property="og:site_name" content="Witchbot - x.com" />
                                <meta property="og:image" content="{thumbnailUrlH}" />
                                <meta property="og:url" content="https://x.com/{screenName}/status/{tweetId}"/>
                                <meta http-equiv="refresh" content="0;url=https://x.com/{screenName}/status/{tweetId}" />
                                <link rel="apple-touch-icon" href="{avatarUrlH}" />
                                <link rel="canonical" href="https://x.com/{screenName}/status/{tweetId}"/>
                                <link rel="alternate" type="application/json+oembed" href="{oembedUrlH}" title="{authorNameH}" />
                                <link rel="alternate" type="application/activity+json" href="{baseUrl}/users/{screenName}/statuses/{StatusId(tweetData.Tweet, tweetId, language)}" />
                                <link rel="icon" sizes="32x32" type="image/png" href="{baseUrl}/icon32twitter.png" />
                        </head>
                    </html>
                """;
                return Results.Content(html, "text/html");
            }
            // Tweets without video. The bot links these only when someone asks for it, with a command or a translation.
            return SimpleLanding(tweetData.Tweet!, tweetId, baseUrl, language);
        }

        /// <summary>The page Discord reads first, for tweets with pictures, a quoted tweet or only text.</summary>
        private static IResult SimpleLanding(Tweet tweet, string tweetId, string baseUrl, string language)
        {
            string screenName = tweet.Author?.ScreenName ?? "";
            string title = $"{tweet.Author?.Name ?? "Unknown user"} (@{screenName})";
            string tweetUrl = $"https://x.com/{screenName}/status/{tweetId}";
            string? firstPhoto = MediaItems(MediaSource(tweet)).FirstOrDefault(m => m.Type == "photo")?.Url;
            string imageTags = firstPhoto == null ? "" : $"""
                <meta property="twitter:card" content="summary_large_image" />
                        <meta property="og:image" content="{TextFormat.Html(firstPhoto)}" />
                """;

            string oembedUrl = $"{baseUrl}/oembed" +
                $"?text={Uri.EscapeDataString(StatsText(tweet))}" +
                $"&status={Uri.EscapeDataString(tweetId)}" +
                $"&author={Uri.EscapeDataString(screenName)}";

            string html = $"""
                <html>
                    <head>
                        <meta name="theme-color" content="#0011ff" />
                        {imageTags}
                        <meta property="og:title" content="{TextFormat.Html(title)}" />
                        <meta property="og:description" content="{TextFormat.Html(PlainText(tweet))}" />
                        <meta property="og:site_name" content="Witchbot - x.com" />
                        <meta property="og:url" content="{tweetUrl}" />
                        <meta http-equiv="refresh" content="0;url={tweetUrl}" />
                        <link rel="canonical" href="{tweetUrl}" />
                        <link rel="alternate" type="application/json+oembed" href="{TextFormat.Html(oembedUrl)}" title="{TextFormat.Html(title)}" />
                        <link rel="alternate" type="application/activity+json" href="{baseUrl}/users/{screenName}/statuses/{StatusId(tweet, tweetId, language)}" />
                        <link rel="icon" sizes="32x32" type="image/png" href="{baseUrl}/icon32twitter.png" />
                    </head>
                </html>
                """;
            return Results.Content(html, "text/html; charset=utf-8");
        }

        private static bool IsTranslated(Tweet tweet) => !string.IsNullOrWhiteSpace(tweet.Translation?.Text);

        /// <summary>True when the tweet or the tweet it quotes was translated.</summary>
        private static bool HasTranslation(Tweet tweet) => IsTranslated(tweet) || tweet.Quote != null && IsTranslated(tweet.Quote);

        /// <summary>A translated tweet needs an ID that also holds the language, so the status route knows it too.</summary>
        private static string StatusId(Tweet? tweet, string tweetId, string language) =>
            tweet != null && language.Length > 0 && HasTranslation(tweet) ? TranslatedTweetId.ToStatusId(tweetId, language) : tweetId;

        /// <summary>"Translated from Japanese", or "" for a tweet in its own words.</summary>
        private static string TranslationNote(Tweet tweet)
        {
            if (!IsTranslated(tweet)) return "";

            string name = tweet.Translation!.SourceLanguageName ?? "";
            // A language FxTwitter has no name for arrives as "language_xx".
            if (name.Length == 0 || name.StartsWith("language_")) name = (tweet.Translation.SourceLanguage ?? "").ToUpperInvariant();
            return name.Length == 0 ? "🌐 Translated" : $"🌐 Translated from {name}";
        }

        private static string BodyText(Tweet tweet) => (IsTranslated(tweet) ? tweet.Translation!.Text : tweet.Text) ?? "";

        /// <summary>The text for the plain (fallback) embed.</summary>
        private static string PlainText(Tweet tweet) =>
            IsTranslated(tweet) ? $"{TranslationNote(tweet)}\n\n{BodyText(tweet)}" : BodyText(tweet);

        private static string StatsText(Tweet tweet)
        {
            var parts = new List<string>();
            if (tweet.Replies > 0) parts.Add($"💬 {TextFormat.Count(tweet.Replies)}");
            if (tweet.Retweets > 0) parts.Add($"🔁 {TextFormat.Count(tweet.Retweets)}");
            if (tweet.Likes > 0) parts.Add($"❤️ {TextFormat.Count(tweet.Likes)}");
            if (tweet.Views > 0) parts.Add($"👁️ {TextFormat.Count(tweet.Views)}");
            return string.Join("   ", parts);
        }

        /// <summary>Every photo, video and gif of the tweet, in the order they were posted.</summary>
        private static List<Video> MediaItems(Tweet tweet)
        {
            var all = tweet.Media?.All ?? new List<Video>();
            var videos = tweet.Media?.Videos ?? new List<Video>();

            // Older or unusual answers may lack the full list. Then show at least the videos.
            bool videosMissing = videos.Count > 0 && !all.Any(m => m.Type is "video" or "gif");
            return videosMissing ? videos : all;
        }

        /// <summary>
        /// The tweet whose pictures and videos we show: the tweet itself, or the tweet it quotes when it has none of its own.
        /// </summary>
        private static Tweet MediaSource(Tweet tweet)
        {
            bool useQuote = MediaItems(tweet).Count == 0 && tweet.Quote != null && MediaItems(tweet.Quote).Count > 0;
            return useQuote ? tweet.Quote! : tweet;
        }

        /// <summary>The ID that belongs to MediaSource. Our gif links need it, because gifs are stored per tweet.</summary>
        private static string MediaSourceId(Tweet tweet, string tweetId)
        {
            Tweet source = MediaSource(tweet);
            if (source == tweet) return tweetId;

            string sourceId = TweetIdFromUrl(source.Url);
            return sourceId.Length > 0 ? sourceId : tweetId;
        }

        /// <summary>Takes 123 out of "https://x.com/name/status/123", or returns "" when there is no ID in there.</summary>
        private static string TweetIdFromUrl(string? url) => Regex.Match(url ?? "", @"/status/(\d+)").Groups[1].Value;

        /// <summary>Gets a tweet, translated if a language is given. Returns null when it can't be found.</summary>
        private static async Task<FxTwitterResponse?> FetchTweetAsync(string username, string tweetId, HttpClient httpClient, MemoryCache cache, string language = "")
        {
            FxTwitterResponse? tweetData = await FetchOneTweetAsync(username, tweetId, httpClient, cache, language);

            // FxTwitter usually translates only the tweet we ask for, not the one it quotes. So ask for that one too.
            Tweet? quote = tweetData?.Tweet?.Quote;
            string quoteId = TweetIdFromUrl(quote?.Url);
            if (language.Length > 0 && quote != null && quoteId.Length > 0 && !IsTranslated(quote))
            {
                try
                {
                    var quoteData = await FetchOneTweetAsync(quote.Author?.ScreenName ?? "", quoteId, httpClient, cache, language);
                    quote.Translation = quoteData?.Tweet?.Translation;
                }
                catch (Exception e)
                {
                    Console.WriteLine($"Translating the quoted tweet {quoteId} failed: {e.Message}");   // show it untranslated
                }
            }

            return tweetData;
        }

        private static async Task<FxTwitterResponse?> FetchOneTweetAsync(string username, string tweetId, HttpClient httpClient, MemoryCache cache, string language = "")
        {
            Console.WriteLine($"Request for tweet {tweetId}");

            string cacheKey = language.Length == 0 ? tweetId : $"{tweetId}/{language}";
            if (cache.TryGetValue(cacheKey, out FxTwitterResponse? cached))
            {
                System.Console.WriteLine($"Cache hit for {tweetId}");
                return cached;
            }

            string apiUrl = string.IsNullOrEmpty(username)
                ? $"https://api.fxtwitter.com/status/{tweetId}"
                : $"https://api.fxtwitter.com/{username}/status/{tweetId}";
            if (language.Length > 0) apiUrl += $"/{language}";   // FxTwitter then adds a translation

            Console.WriteLine($"Received request for {apiUrl}");
            var response = await httpClient.GetAsync(apiUrl);

            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"Post not found. {response.StatusCode}. URL: {apiUrl}");
                return null;
            }


            string json = await response.Content.ReadAsStringAsync();
            var tweetData = JsonSerializer.Deserialize<FxTwitterResponse>(json);

            if (tweetData?.Tweet == null)
            {
                Console.WriteLine("Could not parse post data");
                return null;
            }

            cache.Set(cacheKey, tweetData, TimeSpan.FromMinutes(5));
            System.Console.WriteLine($"Cached {tweetId}");

            return tweetData;
        }

        public static async Task<IResult> HasVideo(string username, string tweetId, HttpClient httpClient, MemoryCache cache, string language = "")
        {
            FxTwitterResponse? tweetData = await FetchTweetAsync(username, tweetId, httpClient, cache, language);

            if (tweetData == null)
            {
                System.Console.WriteLine("Twitter post data not found");
                return Results.Json(new { found = false, has_video = false });
            }

            var videos = tweetData.Tweet?.Media?.Videos;


            var hasVideo = videos != null && videos.Any();
            Tweet? tweet = tweetData.Tweet;

            // has_video is about the tweet itself. is_gif also counts a gif in the quoted tweet,
            // because the bot has to wait for that one just the same.
            bool isGif = tweet != null && MediaItems(MediaSource(tweet)).Any(m => m.Type == "gif");
            return Results.Json(new
            {
                found = true,
                has_video = hasVideo,
                is_gif = isGif,
                is_translated = tweet != null && HasTranslation(tweet)
            });
        }

        public static async Task<IResult> HandleActivityAsync(string username, string tweetId, HttpClient httpClient, MemoryCache cache, string baseUrl, string language = "")
        {
            FxTwitterResponse? tweetData = await FetchTweetAsync(username, tweetId, httpClient, cache, language);
            if (tweetData?.Tweet == null) return Results.NotFound("not found");

            var tweet = tweetData.Tweet;

            string screenName = tweet.Author?.ScreenName ?? "";
            string statusUrl = $"https://x.com/{screenName}/status/{tweetId}";

            string statsText = StatsText(tweet);

            string contentHtml = TextFormat.Html(BodyText(tweet)).Replace("\n", "<br>");
            if (IsTranslated(tweet)) contentHtml = $"<b>{TextFormat.Html(TranslationNote(tweet))}</b><br><br>{contentHtml}";

            var quote = tweet.Quote;
            if (quote != null)
            {
                string qName = System.Net.WebUtility.HtmlEncode(quote.Author?.Name ?? "Unknown");
                string qHandle = quote.Author?.ScreenName ?? "";
                string qText = TextFormat.Html(BodyText(quote)).Replace("\n", "<br>");
                if (IsTranslated(quote)) qText = $"<b>{TextFormat.Html(TranslationNote(quote))}</b><br>{qText}";
                string qUrl = quote.Url ?? $"https://x.com/{qHandle}";

                contentHtml +=
                    $"<br><br><blockquote>" +
                    $"<b><a href=\"{qUrl}\">Quoting</a> {qName} " +
                    $"(<a href=\"https://x.com/{qHandle}\">@{qHandle}</a>)</b>" +
                    $"<br><br>{qText}</blockquote>";
            }

            if (statsText.Length > 0)
                contentHtml += (contentHtml.Length > 0 ? "<br><br>" : "") + statsText;

            string createdAt = DateTimeOffset.FromUnixTimeSeconds(tweet.CreatedTimestamp)
                .UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'");

            var response = new
            {
                id = StatusId(tweet, tweetId, language),
                url = statusUrl,
                uri = statusUrl,
                created_at = createdAt,
                edited_at = (string?)null,
                reblog = (object?)null,
                in_reply_to_id = (string?)null,
                in_reply_to_account_id = (string?)null,
                language = "en",
                content = contentHtml,
                spoiler_text = "",
                visibility = "public",
                application = new { name = "Witch", website = (string?)null },
                account = new
                {
                    id = StatusId(tweet, tweetId, language),
                    display_name = tweet.Author?.Name ?? "",
                    username = screenName,
                    acct = screenName,
                    url = statusUrl,
                    uri = statusUrl,
                    created_at = createdAt,
                    locked = false,
                    bot = false,
                    discoverable = true,
                    group = false,
                    avatar = tweet.Author?.AvatarUrl,
                    avatar_static = tweet.Author?.AvatarUrl,
                    emojis = Array.Empty<object>(),
                    fields = Array.Empty<object>()
                },
                media_attachments = BuildMedia(MediaSourceId(tweet, tweetId), MediaSource(tweet), baseUrl),
                mentions = Array.Empty<object>(),
                tags = Array.Empty<object>(),
                emojis = Array.Empty<object>(),
                card = (object?)null,
                poll = (object?)null
            };
            return Results.Json(response);
        }

        /// <summary>
        /// Every photo, video and gif of the tweet, in the order they were posted.
        /// Gifs point at our own /gif route, which serves them as webp; the rest points straight at Twitter.
        /// </summary>
        private static List<object> BuildMedia(string tweetId, Tweet tweet, string baseUrl)
        {
            var attachments = new List<object>();
            int videoIndex = 0;   // position among the videos and gifs only, because /gif/{id}/{index} counts those
            foreach (Video item in MediaItems(tweet))
            {
                string number = (attachments.Count + 1).ToString();
                switch (item.Type)
                {
                    case "photo":
                        attachments.Add(MastodonStatus.Attachment(number, "image", item.Url ?? "", item.Url, item.Width, item.Height));
                        break;

                    case "gif":
                        attachments.Add(MastodonStatus.Attachment(number, "image", $"{baseUrl}/gif/{tweetId}/{videoIndex}.webp", item.ThumbnailUrl, item.Width, item.Height));
                        videoIndex++;
                        break;

                    case "video":
                    case null:
                        attachments.Add(MastodonStatus.Attachment(number, "video", BestVideoUrl(item), item.ThumbnailUrl, item.Width, item.Height));
                        videoIndex++;
                        break;
                }
            }

            return attachments;
        }

        /// <summary>The highest quality mp4, or the default link when no mp4 is listed.</summary>
        private static string BestVideoUrl(Video video)
        {
            var bestFormat = video.Formats?
                .Where(f => f.Container == "mp4" && f.Url != null)
                .OrderByDescending(f => f.Bitrate)
                .FirstOrDefault();

            return bestFormat?.Url ?? video.Url ?? "";
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<Task<bool>>> InFlight = new();
        private static readonly TimeSpan TranscodeTimeout = TimeSpan.FromSeconds(60);
        private static readonly string GifFolder = Path.Combine(Path.GetTempPath(), "twittergifs");
        private const long MaxGifCacheBytes = 2L * 1024 * 1024 * 1024;   // 2 GB

        /// <summary>
        /// Makes sure the webp for one gif of this tweet exists on disk, transcoding it if needed.
        /// Returns its path, or null when it could not be made. Never throws.
        /// If several callers ask for the same gif at once, they all wait for the same single transcode.
        /// </summary>
        private static async Task<string?> EnsureGifAsync(string tweetId, int index, HttpClient httpClient, MemoryCache cache)
        {
            // The ID becomes part of a file name, so accept digits only.
            if (tweetId.Length == 0 || !tweetId.All(char.IsAsciiDigit) || index < 0) return null;

            string key = $"{tweetId}_{index}";
            string webpPath = Path.Combine(GifFolder, key + ".webp");
            if (File.Exists(webpPath))
            {
                FileCache.Touch(webpPath);
                return webpPath;
            }

            Directory.CreateDirectory(GifFolder);

            // Lazy makes sure only one transcode ever starts per gif, even if two requests arrive at the same moment.
            var transcode = InFlight.GetOrAdd(key,
                _ => new Lazy<Task<bool>>(() => TranscodeAsync(tweetId, index, httpClient, cache, key, webpPath)));
            try
            {
                return await transcode.Value ? webpPath : null;
            }
            finally
            {
                InFlight.TryRemove(key, out _);
            }
        }

        /// <summary>Makes every gif in the tweet, one after the other. True when all of them are ready. Never throws.</summary>
        private static async Task<bool> EnsureAllGifsAsync(string tweetId, HttpClient httpClient, MemoryCache cache)
        {
            try
            {
                var tweetData = await FetchTweetAsync("", tweetId, httpClient, cache);
                if (tweetData?.Tweet == null) return false;

                // The gifs can belong to the quoted tweet. They're stored under that tweet's own ID.
                tweetId = MediaSourceId(tweetData.Tweet, tweetId);
                var videos = MediaSource(tweetData.Tweet).Media?.Videos;
                if (videos == null) return false;

                bool allReady = true;
                for (int i = 0; i < videos.Count; i++)
                {
                    if (videos[i].Type != "gif") continue;
                    if (await EnsureGifAsync(tweetId, i, httpClient, cache) == null) allReady = false;
                }
                return allReady;
            }
            catch (Exception e)
            {
                Console.WriteLine($"Preparing gifs for {tweetId} failed: {e.Message}");
                return false;
            }
        }

        /// <summary>Called by the bot before it posts a gif link. Answers only once every webp is ready (or failed).</summary>
        public static async Task<IResult> PrepareGifAsync(string tweetId, HttpClient httpClient, MemoryCache cache)
        {
            bool ok = await EnsureAllGifsAsync(tweetId, httpClient, cache);
            return Results.Json(new { ok });
        }

        public static async Task<IResult> HandleGifAsync(string tweetId, int index, HttpClient httpClient, MemoryCache cache)
        {
            string? path = await EnsureGifAsync(tweetId, index, httpClient, cache);
            return path == null ? Results.NotFound("no gif") : Results.File(path, "image/webp");
        }

        private static async Task<bool> TranscodeAsync(string tweetId, int index, HttpClient httpClient, MemoryCache cache, string key, string webpPath)
        {
            string mp4Path = Path.Combine(GifFolder, $"{key}.mp4");
            string tempPath = Path.Combine(GifFolder, $"{key}.tmp.webp");
            var timer = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                var tweetData = await FetchTweetAsync("", tweetId, httpClient, cache);
                var video = tweetData?.Tweet?.Media?.Videos?.ElementAtOrDefault(index);
                if (video?.Url == null || video.Type != "gif") return false;

                Console.WriteLine($"Transcoding gif {key}");

                var bytes = await httpClient.GetByteArrayAsync(video.Url);
                await File.WriteAllBytesAsync(mp4Path, bytes);

                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "ffmpeg",
                    RedirectStandardError = true
                };
                foreach (string arg in new[] { "-y", "-loglevel", "error", "-i", mp4Path,
                                               "-c:v", "libwebp", "-q:v", "75", "-loop", "0", tempPath })
                {
                    psi.ArgumentList.Add(arg);
                }

                using var proc = System.Diagnostics.Process.Start(psi)!;

                // Read ffmpeg's error output while it runs. If nobody reads it, the output buffer
                // can fill up and ffmpeg freezes waiting for someone to empty it.
                Task<string> stderr = proc.StandardError.ReadToEndAsync();

                using var timeout = new CancellationTokenSource(TranscodeTimeout);
                try
                {
                    await proc.WaitForExitAsync(timeout.Token);
                }
                catch (OperationCanceledException)
                {
                    proc.Kill(entireProcessTree: true);
                    Console.WriteLine($"ffmpeg timed out for {key} after {TranscodeTimeout.TotalSeconds}s");
                    return false;
                }

                string errors = await stderr;
                if (proc.ExitCode != 0 || !File.Exists(tempPath))
                {
                    Console.WriteLine($"ffmpeg failed for {key}: {errors}");
                    return false;
                }

                File.Move(tempPath, webpPath, overwrite: true);
                FileCache.Trim(GifFolder, "*.webp", MaxGifCacheBytes, "Twitter gif");
                Console.WriteLine($"Transcode complete for {key} in {timer.Elapsed.TotalSeconds:0.0}s");
                return true;
            }
            catch (Exception e)
            {
                Console.WriteLine($"Gif transcode failed for {key}: {e.Message}");
                return false;
            }
            finally
            {
                try { File.Delete(mp4Path); } catch { }
                try { File.Delete(tempPath); } catch { }
            }
        }
    }
}
