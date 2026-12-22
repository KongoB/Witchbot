using System.Net.Mime;
using DSharpPlus;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using Newtonsoft.Json;
using vxtwitterbot.config;

namespace vxtwitterbot.Functions
{
    public class Services
    {

        public static async Task LinkMessageFix(DiscordClient sender, MessageCreatedEventArgs e, JSONReader jsonReader, HttpClient httpClient)
        {
            // Our own replies can contain ordinary links too. Never answer ourselves.
            if (e.Author.Id == sender.CurrentUser.Id) return;

            string message = e.Message.Content;

            if (jsonReader.FilteredWebsites.Any(item => message.Contains(item)) &&
                !jsonReader.IgnoredWebsites.Any(item => message.Contains(item)) &&
                !message.Contains("nofix") &&
                !jsonReader.IgnoredPeople.Contains(e.Author.Id.ToString()) &&
                !Links.CheckIfLinkHasBrackets(message))
            {
                await PostFixAsync(e, message, jsonReader, httpClient);
            }
        }

        private static async Task PostFixAsync(MessageCreatedEventArgs e, string message, JSONReader jsonReader, HttpClient httpClient)
        {
            DiscordMessage? reply = null;
            bool posted = false;
            bool nsfwChannel = e.Channel.IsNSFW || (e.Channel.Parent?.IsNSFW ?? false);

            try
            {
                LinkFix? fix = await Sites.BuildFixAsync(message, httpClient, jsonReader, nsfwChannel);
                if (fix == null) return;   // nothing we can improve: stay silent

                string footer = $"\nPosted by {e.Message.Author?.Mention}";
                var finalMessage = new DiscordMessageBuilder()
                    .WithContent(fix.Content + footer)
                    .WithAllowedMentions(Mentions.None);

                if (fix.PrepareUrls.Count > 0)
                {
                    // Gifs, Reddit videos and Instagram videos have to be fetched first. Show a placeholder, wait, then swap in the link,
                    // so Discord only looks at the link once the file is ready.
                    var placeholder = new DiscordMessageBuilder()
                        .WithContent("⏳ Processing…" + footer)
                        .WithAllowedMentions(Mentions.None);

                    reply = await e.Message.RespondAsync(placeholder);
                    await Task.WhenAll(fix.PrepareUrls.Select(url => PrepareAsync(url, httpClient)));
                    await reply.ModifyAsync(finalMessage);
                }
                else
                {
                    reply = await e.Message.RespondAsync(finalMessage);
                }
                posted = true;

                await e.Message.ModifyEmbedSuppressionAsync(hideEmbeds: true);
                await Task.Delay(2000);
                if (e.Message.Embeds.Any())
                {
                    await e.Message.ModifyEmbedSuppressionAsync(hideEmbeds: true);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Link fix failed: {ex.GetType().Name}: {ex.Message}");

                // Don't leave a "Processing" message hanging if something broke half-way.
                if (reply is not null && !posted)
                {
                    try { await reply.DeleteAsync(); } catch { }
                }
            }
        }

        /// <summary>
        /// Asks the embedserver to finish one gif or video, and returns once it's ready (or has failed).
        /// Failures are not fatal: we post the link anyway.
        /// </summary>
        public static async Task PrepareAsync(string url, HttpClient httpClient)
        {
            try
            {
                using var response = await httpClient.GetAsync(url);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Prepare failed ({url}): {ex.Message}");
            }
        }

        private static async Task Respond(MessageCreatedEventArgs e, DiscordMessageBuilder message)
        {
            await e.Message.RespondAsync(message);
        }

        public static async Task Utility(DiscordClient sender, MessageCreatedEventArgs e)
        {

            if (e.Message.Content.Contains(":ASgibsHiss:"))
            {
                await e.Message.CreateReactionAsync(DiscordEmoji.FromName(sender, ":FL_Scared:"));
            }

            if (e.Message.MentionedUsers.Contains(sender.CurrentUser) && e.Message.Reference == null)
            {
                if (e.Message.Content.Contains("help"))
                {
                    await e.Message.RespondAsync("You can include \"nofix\" in your message to make me ignore a message\nAdd /en to the end of a Twitter link to translate the tweet to English (other languages work too, like /de)\nReply to a message I posted with the word \"delete\" to delete my message (it has to be a reply to your message).");
                }
                else
                {
                    await e.Message.RespondAsync("Ping!");
                }
            }
        }

        public static async Task DeleteMessage(DiscordClient sender, MessageCreatedEventArgs e)
        {

            if (e.Message.Content.Trim().ToLower() == "delete" 
                && e.Message.Reference != null)
            {
                var frickMyDisgustingChungusLife = await e.Channel.GetMessageAsync(e.Message.Reference.Message.Id);

                if (frickMyDisgustingChungusLife is null) return;
                if (frickMyDisgustingChungusLife.Author is null) return;

                if(frickMyDisgustingChungusLife.Author.Id == sender.CurrentUser.Id 
                    && frickMyDisgustingChungusLife.MentionedUsers.Any(u => u.Id == e.Message.Author?.Id))
                {
                    await frickMyDisgustingChungusLife.DeleteAsync();
                }
            }
        }

    }
}