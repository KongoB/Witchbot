using System.ComponentModel;
using DSharpPlus.Commands;
using DSharpPlus.Commands.Processors.MessageCommands;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Commands.Processors.SlashCommands.Metadata;
using DSharpPlus.Commands.Trees.Metadata;
using DSharpPlus.Entities;
using vxtwitterbot.config;

namespace vxtwitterbot.Functions
{
    /// <summary>The things our commands need. DSharpPlus hands this to FixCommands whenever someone uses a command.</summary>
    public record FixTools(JSONReader Config, HttpClient HttpClient);

    /// <summary>
    /// Commands for places where the bot can't read messages by itself, such as your DMs with a friend.
    /// "UserInstall" lets people add the bot to their own account, and "PrivateChannel" means DMs and group DMs.
    /// </summary>
    public class FixCommands(FixTools tools)
    {
        /// <summary>
        /// Right-click a message (or hold it on a phone) -> Apps -> Fix embed.
        /// On your own message this also hides the original preview. Other people's messages stay as they are.
        /// </summary>
        [Command("fix_embed"), DisplayName("Fix embed")]
        [SlashCommandTypes(DiscordApplicationCommandType.MessageContextMenu)]
        [InteractionInstallType(DiscordApplicationIntegrationType.GuildInstall, DiscordApplicationIntegrationType.UserInstall)]
        [InteractionAllowedContexts(DiscordInteractionContextType.Guild, DiscordInteractionContextType.BotDM, DiscordInteractionContextType.PrivateChannel)]
        [AllowDMUsage]
        public async ValueTask FixMessageAsync(MessageCommandContext context, DiscordMessage message)
        {
            await FixAsync(context, message.Content, message.Author, message);
        }

        /// <summary>/fix link: posts a link of your own with a proper embed.</summary>
        [Command("fix"), Description("Posts a Twitter, Reddit or Instagram link with a proper embed")]
        [SlashCommandTypes(DiscordApplicationCommandType.SlashCommand)]
        [InteractionInstallType(DiscordApplicationIntegrationType.GuildInstall, DiscordApplicationIntegrationType.UserInstall)]
        [InteractionAllowedContexts(DiscordInteractionContextType.Guild, DiscordInteractionContextType.BotDM, DiscordInteractionContextType.PrivateChannel)]
        [AllowDMUsage]
        public async ValueTask FixLinkAsync(SlashCommandContext context, [Description("The link to fix. Add /en to a tweet to translate it to English")] string link)
        {
            await FixAsync(context, link, context.User);
        }

        private async Task FixAsync(SlashCommandContext context, string? text, DiscordUser? postedBy, DiscordMessage? original = null)
        {
            try
            {
                // "ephemeral" means only the person who used the command sees the answer.
                if (string.IsNullOrEmpty(text) || !tools.Config.FilteredWebsites.Any(site => text.Contains(site)))
                {
                    await context.RespondAsync("I don't see a Twitter, Reddit or Instagram link in there.", ephemeral: true);
                    return;
                }

                // Discord wants an answer within 3 seconds. This shows "Witchbot is thinking..." and buys us 15 minutes.
                await context.DeferResponseAsync();

                // In a DM there is no NSFW setting, so only cover NSFW posts in servers.
                bool nsfwAllowed = context.Interaction.GuildId == null || context.Channel.IsNSFW;

                LinkFix? fix = await Sites.BuildFixAsync(text, tools.HttpClient, tools.Config, nsfwAllowed, fromCommand: true);
                if (fix == null)
                {
                    await context.EditResponseAsync("I couldn't open that link. It may be private or deleted.");
                    return;
                }

                await Task.WhenAll(fix.PrepareUrls.Select(url => Services.PrepareAsync(url, tools.HttpClient)));

                bool hidden = original != null && await TryHidePreviewsAsync(context, original);
                string content = hidden ? fix.Content : fix.FixedLinksOnly;

                // DSharpPlus doesn't notify anyone from command answers unless we ask it to, so this won't ping them.
                string footer = postedBy == null ? "" : $"\nPosted by {postedBy.Mention}";
                await context.EditResponseAsync(content + footer);
            }
            catch (Exception e)
            {
                Console.WriteLine($"Fix command failed: {e.GetType().Name}: {e.Message}");
            }
        }

        /// <summary>
        /// Hides the previews of the original message, but only when its own author asked for the fix.
        /// Returns false when they stay visible. In DMs that is always so: Discord doesn't let a bot change messages there.
        /// </summary>
        private static async Task<bool> TryHidePreviewsAsync(SlashCommandContext context, DiscordMessage original)
        {
            if (original.Author?.Id != context.User.Id || context.Interaction.GuildId == null) return false;

            try
            {
                await original.ModifyEmbedSuppressionAsync(hideEmbeds: true);
                return true;
            }
            catch (Exception e)
            {
                // The bot isn't in this server, or isn't allowed to manage messages here.
                Console.WriteLine($"Could not hide the original preview: {e.GetType().Name}: {e.Message}");
                return false;
            }
        }
    }
}
