namespace embedserver
{
    public static class InstagramRoutes
    {
        public static void MapInstagramRoutes(this WebApplication app, InstagramClient instagram, string baseUrl)
        {
            // For troubleshooting: shows what we got for a post. Public on purpose, like the Reddit one.
            app.MapGet("/instagram/debug/{code}", async (string code) =>
            {
                InstagramPost? post = await instagram.GetPostAsync(code);
                return post == null ? Results.NotFound("could not fetch post (see server log)") : Results.Json(post);
            });

            // Called by the bot before it posts anything. nginx blocks it from the internet.
            app.MapGet("/instagram/info/{code}", async (string code) =>
            {
                return Results.Json(new { ok = await instagram.GetPostAsync(code) != null });
            });

            // The photos and videos themselves. Numbers count from 1.
            app.MapGet("/instagram/media/{code}/{number:int}.mp4", async (string code, int number) =>
            {
                return await InstagramHandler.MediaAsync(code, number, wantsVideo: true, instagram);
            });

            app.MapGet("/instagram/media/{code}/{number:int}.jpg", async (string code, int number) =>
            {
                return await InstagramHandler.MediaAsync(code, number, wantsVideo: false, instagram);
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
