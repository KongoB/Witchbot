namespace embedserver
{
    public static class RedditRoutes
    {
        public static void MapRedditRoutes(this WebApplication app, RedditClient reddit, RedditVideoService videos, string baseUrl)
        {
            // For troubleshooting: shows how a post was fetched and classified. Public on purpose.
            app.MapGet("/reddit/debug/{id}", async (string id) =>
            {
                RedditPost? post = await reddit.GetPostAsync(id);
                return post == null ? Results.NotFound("could not fetch post (see server log)") : Results.Json(post);
            });

            // Called by the bot once a day, so it can warn before the Reddit cookie runs out.
            app.MapGet("/reddit/session", () =>
            {
                double? days = (reddit.SessionExpires - DateTimeOffset.UtcNow)?.TotalDays;
                return Results.Json(new { days_left = days == null ? (int?)null : (int)Math.Floor(days.Value) });
            });

            // Called by the bot (not by Discord) before it posts anything.
            // nginx blocks info, prepare and session from the internet; the bot reaches them inside Docker.
            // "info" is quick: can we read this post, is it NSFW, does it have a video that needs merging?
            app.MapGet("/reddit/info/{id}", async (string id) =>
            {
                return Info(await reddit.GetPostAsync(id));
            });

            app.MapGet("/reddit/info/share/{subreddit}/{code}", async (string subreddit, string code) =>
            {
                string? id = await reddit.ResolveShareLinkAsync(subreddit, code);
                return Info(id == null ? null : await reddit.GetPostAsync(id));
            });

            // "prepare" waits until the merged video is on disk, so the bot can post the link afterwards.
            app.MapGet("/reddit/prepare/{id}", async (string id) =>
            {
                RedditPost? post = await reddit.GetPostAsync(id);
                string? path = post == null ? null : await videos.GetOrCreateAsync(post);
                return Results.Json(new { ok = path != null });
            });

            // The merged video file. If it isn't on disk (first request, or it was cleaned up), this waits
            // for the merge. If the merge fails, it sends the viewer to Reddit's silent file instead.
            app.MapGet("/reddit/video/{id}.mp4", async (string id) =>
            {
                RedditPost? post = await reddit.GetPostAsync(id);
                if (post?.Video == null) return Results.NotFound("no video");

                string? path = await videos.GetOrCreateAsync(post);
                if (path == null) return Results.Redirect(post.Video.FallbackUrl);

                // enableRangeProcessing lets the player ask for parts of the file, which is how seeking works.
                return Results.File(path, "video/mp4", enableRangeProcessing: true);
            });

            // Landing pages. The paths copy Reddit's own, so swapping reddit.com for our domain just works.
            // {*rest} swallows whatever follows the ID (the title slug, a trailing slash, or nothing).
            app.MapGet("/r/{subreddit}/comments/{id}/{*rest}", async (string id) =>
            {
                return await RedditHandler.LandingAsync(id, reddit, videos, baseUrl);
            });

            // Share links from the Reddit app: /r/sub/s/CODE. Find the real post first, then behave as above.
            app.MapGet("/r/{subreddit}/s/{code}", async (string subreddit, string code) =>
            {
                string? id = await reddit.ResolveShareLinkAsync(subreddit, code);
                if (id == null)
                {
                    return Results.Redirect($"https://www.reddit.com/r/{Uri.EscapeDataString(subreddit)}/s/{Uri.EscapeDataString(code)}");
                }

                return await RedditHandler.LandingAsync(id, reddit, videos, baseUrl);
            });

            app.MapGet("/user/{name}/comments/{id}/{*rest}", async (string id) =>
            {
                return await RedditHandler.LandingAsync(id, reddit, videos, baseUrl);
            });

            app.MapGet("/u/{name}/comments/{id}/{*rest}", async (string id) =>
            {
                return await RedditHandler.LandingAsync(id, reddit, videos, baseUrl);
            });

            app.MapGet("/comments/{id}/{*rest}", async (string id) =>
            {
                return await RedditHandler.LandingAsync(id, reddit, videos, baseUrl);
            });

            
        }

        private static IResult Info(RedditPost? post)
        {
            if (post == null) return Results.Json(new { ok = false });

            return Results.Json(new
            {
                ok = true,
                id = post.Id,
                type = post.Type.ToString(),
                nsfw = post.Nsfw,
                needs_merge = RedditVideoService.NeedsMerge(post)
            });
        }
    }
}
