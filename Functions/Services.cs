using System.Collections.Concurrent;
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

        // How long after posting we still follow someone's edits, for example when they add "/en" to their link.
        private static readonly TimeSpan EditWindow = TimeSpan.FromSeconds(30);

        // The messages we are following right now, by message ID. This lives in memory only.
        private static readonly ConcurrentDictionary<ulong, FollowedMessage> Followed = new();

        private class FollowedMessage
        {
            public string Text = "";                             // what the message said when we last looked
            public DiscordMessage? Reply;                        // our answer, if we gave one
            public string ReplyContent = "";
            public readonly SemaphoreSlim Lock = new(1, 1);      // so an edit waits until we're done with the original
        }

        public static async Task LinkMessageFix(DiscordClient sender, MessageCreatedEventArgs e, JSONReader jsonReader, HttpClient httpClient)
        {
            string text = e.Message.Content;
            if (!ShouldHandle(sender, e.Author, text, jsonReader)) return;

            // Follow the message even if we end up not answering: adding "/en" later can change that.
            var followed = new FollowedMessage();
            Followed[e.Message.Id] = followed;
            _ = StopFollowingLaterAsync(e.Message.Id);

            await HandleTextAsync(e.Message, e.Channel, text, followed, jsonReader, httpClient);
        }

        /// <summary>
        /// Discord calls this for every edit, but also when a link preview appears or gets hidden.
        /// HandleTextAsync ignores those, because the text is still the same.
        /// </summary>
        public static async Task LinkMessageEdited(DiscordClient sender, MessageUpdatedEventArgs e, JSONReader jsonReader, HttpClient httpClient)
        {
            if (!Followed.TryGetValue(e.Message.Id, out FollowedMessage? followed)) return;

            string text = e.Message.Content;
            if (e.Message.Author is null || !ShouldHandle(sender, e.Message.Author, text, jsonReader)) return;

            await HandleTextAsync(e.Message, e.Channel, text, followed, jsonReader, httpClient);
        }

        private static async Task StopFollowingLaterAsync(ulong messageId)
        {
            await Task.Delay(EditWindow);
            Followed.TryRemove(messageId, out _);
        }

        private static bool ShouldHandle(DiscordClient sender, DiscordUser author, string? text, JSONReader jsonReader)
        {
            return !string.IsNullOrEmpty(text) &&
                author.Id != sender.CurrentUser.Id &&   // our own replies can contain ordinary links too: never answer ourselves
                jsonReader.FilteredWebsites.Any(item => text.Contains(item)) &&
                !jsonReader.IgnoredWebsites.Any(item => text.Contains(item)) &&
                !text.Contains("nofix") &&
                !jsonReader.IgnoredPeople.Contains(author.Id.ToString()) &&
                !Links.CheckIfLinkHasBrackets(text);
        }

        private static async Task HandleTextAsync(DiscordMessage message, DiscordChannel channel, string text, FollowedMessage followed, JSONReader jsonReader, HttpClient httpClient)
        {
            await followed.Lock.WaitAsync();
            try
            {
                if (text == followed.Text) return;   // nothing was really edited
                followed.Text = text;

                await PostFixAsync(message, channel, text, followed, jsonReader, httpClient);
            }
            finally
            {
                followed.Lock.Release();
            }
        }

        /// <summary>Answers a message with improved links, or updates our earlier answer after an edit.</summary>
        private static async Task PostFixAsync(DiscordMessage message, DiscordChannel channel, string text, FollowedMessage followed, JSONReader jsonReader, HttpClient httpClient)
        {
            DiscordMessage? placeholderReply = null;
            bool nsfwChannel = channel.IsNSFW || (channel.Parent?.IsNSFW ?? false);

            try
            {
                LinkFix? fix = await Sites.BuildFixAsync(text, httpClient, jsonReader, nsfwChannel);
                if (fix == null) return;   // nothing we can improve: stay silent, or leave our earlier answer as it is

                string footer = $"\nPosted by {message.Author?.Mention}";
                string content = fix.Content + footer;
                if (content == followed.ReplyContent) return;   // the edit didn't change any links

                if (fix.PrepareUrls.Count > 0)
                {
                    // Gifs, Reddit videos and Instagram videos have to be fetched first. Show a placeholder, wait, then
                    // swap in the link, so Discord only looks at the link once the file is ready.
                    // After an edit our earlier answer is still there, so it simply stays until the new one is ready.
                    if (followed.Reply is null)
                        placeholderReply = await message.RespondAsync(WithoutPings("⏳ Processing…" + footer));

                    await Task.WhenAll(fix.PrepareUrls.Select(url => PrepareAsync(url, httpClient)));
                }

                DiscordMessage? existing = followed.Reply ?? placeholderReply;
                followed.Reply = existing is null
                    ? await message.RespondAsync(WithoutPings(content))
                    : await existing.ModifyAsync(WithoutPings(content));
                followed.ReplyContent = content;
                placeholderReply = null;   // it now holds the real answer

                await message.ModifyEmbedSuppressionAsync(hideEmbeds: true);
                await Task.Delay(2000);
                if (message.Embeds.Any())
                {
                    await message.ModifyEmbedSuppressionAsync(hideEmbeds: true);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Link fix failed: {ex.GetType().Name}: {ex.Message}");

                // Don't leave a "Processing" message hanging if something broke half-way.
                if (placeholderReply is not null)
                {
                    try { await placeholderReply.DeleteAsync(); } catch { }
                }
            }
        }

        private static DiscordMessageBuilder WithoutPings(string content) =>
            new DiscordMessageBuilder().WithContent(content).WithAllowedMentions(Mentions.None);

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