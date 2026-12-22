using Microsoft.Extensions.Caching.Memory;

namespace embedserver
{
    public static class TwitterRoutes
    {
        public static void MapTwitterRoutes(this WebApplication app, HttpClient httpClient, MemoryCache cache, string baseUrl)
        {
            app.MapGet("/{username}/status/{tweetId}", async (string username, string tweetId) =>
            {
                return await TweetHandler.HandleAsync(username, tweetId, httpClient, cache, baseUrl);
            });

            // The same tweet translated, for example /bob/status/123/en for English.
            app.MapGet("/{username}/status/{tweetId}/{language:regex(^[A-Za-z]{{2}}$)}", async (string username, string tweetId, string language) =>
            {
                return await TweetHandler.HandleAsync(username, tweetId, httpClient, cache, baseUrl, TranslatedTweetId.CleanLanguage(language));
            });

            app.MapGet("/check/{username}/{tweetId}", async (string username, string tweetId, string? language) =>
            {
                return await TweetHandler.HasVideo(username, tweetId, httpClient, cache, TranslatedTweetId.CleanLanguage(language));
            });

            app.MapGet("/gif/{tweetId}.webp", async (string tweetId) =>
            {
                return await TweetHandler.HandleGifAsync(tweetId, 0, httpClient, cache);
            });

            // A tweet can hold several gifs, so each one has its own number (counting from 0).
            app.MapGet("/gif/{tweetId}/{index:int}.webp", async (string tweetId, int index) =>
            {
                return await TweetHandler.HandleGifAsync(tweetId, index, httpClient, cache);
            });

            // Called by the bot (not Discord) before it posts a gif link. Waits until every webp is ready.
            app.MapGet("/gif/prepare/{tweetId}", async (string tweetId) =>
            {
                return await TweetHandler.PrepareGifAsync(tweetId, httpClient, cache);
            });
        }
    }

}