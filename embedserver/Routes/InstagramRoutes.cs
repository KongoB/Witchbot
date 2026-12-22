namespace embedserver
{
    public static class InstagramRoutes
    {
        public static void MapInstagramRoutes(this WebApplication app, InstagramClient instagram, InstagramVideoService videos, string baseUrl)
        {
            // For troubleshooting: shows what we got for a post. Public on purpose, like the Reddit one.
            app.MapGet("/instagram/debug/{code}", async (string code) =>
            {
                InstagramPost? post = await instagram.GetPostAsync(code);
                return post == null ? Results.NotFound("could not fetch post (see server log)") : Results.Json(post);
            });

            // Called by the bot before it posts anything. nginx blocks info and prepare from the internet.
            app.MapGet("/instagram/info/{code}", async (string code) =>
            {
                InstagramPost? post = await instagram.GetPostAsync(code);
                return Results.Json(new { ok = post != null, needs_download = post != null && videos.NeedsDownload(post) });
            });

            // Waits until the videos are on disk, so the bot can post the link afterwards.
            app.MapGet("/instagram/prepare/{code}", async (string code) =>
            {
                InstagramPost? post = await instagram.GetPostAsync(code);
                return Results.Json(new { ok = post != null && await videos.PrepareAsync(post) });
            });

            // The photos and videos themselves. Numbers count from 1.
            // HEAD asks for the size and type of a file without the file itself; some players do that first.
            app.MapMethods("/instagram/media/{code}/{number:int}.mp4", new[] { "GET", "HEAD" }, async (string code, int number) =>
            {
                return await InstagramHandler.VideoAsync(code, number, instagram, videos);
            });

            app.MapGet("/instagram/media/{code}/{number:int}.jpg", async (string code, int number) =>
            {
                return await InstagramHandler.PictureAsync(code, number, instagram);
            });

            // Landing pages. The paths copy Instagram's own, so swapping instagram.com for our domain just works.
            // Instagram shows the same post under all of them, with or without the username in front.
            foreach (string kind in new[] { "p", "reel", "reels", "tv" })
            {
                string postKind = kind.StartsWith("reel") ? "reel" : "p";

                app.MapGet($"/{kind}/{{code}}", async (string code) =>
                {
                    return await InstagramHandler.LandingAsync(postKind, code, instagram, baseUrl);
                });

                app.MapGet($"/{{username}}/{kind}/{{code}}", async (string code) =>
                {
                    return await InstagramHandler.LandingAsync(postKind, code, instagram, baseUrl);
                });
            }
        }
    }
}
