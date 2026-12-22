using System.Text.Json.Serialization;
using DSharpPlus;
using vxtwitterbot.config;

namespace vxtwitterbot.Functions
{
    /// <summary>The embedserver's answer to "how long is the Reddit cookie still good for?"</summary>
    public class RedditSessionInfo
    {
        [JsonPropertyName("days_left")]
        public int? DaysLeft { get; set; }   // null when there is no cookie, or its date can't be read
    }

    /// <summary>
    /// Checks the Reddit cookie once a day and warns when it is about to expire.
    /// The warning always goes to the log, and also as a DM when "OwnerId" is set in config/settings.json.
    /// </summary>
    public static class RedditSessionWatcher
    {
        private const int WarnWithinDays = 14;

        public static async Task RunAsync(DiscordClient client, JSONReader config, HttpClient httpClient)
        {
            await Task.Delay(TimeSpan.FromMinutes(1));   // give the embedserver time to start

            while (true)
            {
                try
                {
                    var info = await Links.GetJsonAsync<RedditSessionInfo>(httpClient, $"{config.EmbedServerUrl}/reddit/session");
                    if (info?.DaysLeft is int days && days <= WarnWithinDays) await WarnAsync(client, config, days);
                }
                catch (Exception e)
                {
                    // e.g. the owner doesn't accept DMs. Never let this stop the daily check.
                    Console.WriteLine($"Reddit cookie warning failed: {e.Message}");
                }

                await Task.Delay(TimeSpan.FromDays(1));
            }
        }

        private static async Task WarnAsync(DiscordClient client, JSONReader config, int days)
        {
            string text = days < 0
                ? "⚠️ The Reddit cookie has expired, so Reddit embeds have stopped working. Put a new one in `.env` and restart the embedserver."
                : $"⚠️ The Reddit cookie expires in {days} day(s). Put a new one in `.env` and restart the embedserver.";
            Console.WriteLine(text);

            if (!ulong.TryParse(config.OwnerId, out ulong ownerId)) return;

            var owner = await client.GetUserAsync(ownerId);
            await owner.SendMessageAsync(text);
        }
    }
}
