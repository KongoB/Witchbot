using vxtwitterbot.config;

namespace vxtwitterbot.Functions
{
    public class Sites
    {

        /// <summary>
        /// Goes through a message link by link and asks each site whether it can improve it.
        /// Returns null when no link can be improved, and then the bot stays silent.
        ///
        /// Discord can only hide the previews of a whole message, not of one link. So as soon as we fix one link,
        /// the reply repeats all the others too, and their previews show up there instead of disappearing.
        ///
        /// fromCommand: someone asked for this with /fix or "Fix embed". Then we improve every tweet, also the ones
        /// without a video that we normally leave alone.
        /// </summary>
        public static async Task<LinkFix?> BuildFixAsync(string message, HttpClient httpClient, JSONReader config, bool nsfwChannel, bool fromCommand = false)
        {
            bool spoilered = Links.IsSpoilered(message);
            bool anyFixed = false;

            var fix = new LinkFix();
            var allLines = new List<string>();
            var fixedLines = new List<string>();
            var seen = new HashSet<string>();

            foreach (string link in Links.FindLinks(message))
            {
                FixedLink? fixedLink = await FixLinkAsync(link, httpClient, config, fromCommand);
                anyFixed = anyFixed || fixedLink != null;

                string url = fixedLink?.Url ?? link;
                if (!seen.Add(url)) continue;   // same link twice in one message

                bool nsfw = fixedLink?.Nsfw ?? false;
                string line = (spoilered || nsfw && !nsfwChannel) ? $"|| {url} ||" : url;
                if (nsfw) line = "**NSFW**\n" + line;
                allLines.Add(line);
                if (fixedLink != null) fixedLines.Add(line);

                if (fixedLink?.PrepareUrl != null) fix.PrepareUrls.Add(fixedLink.PrepareUrl);
            }

            if (!anyFixed) return null;

            fix.Content = string.Join("\n", allLines);
            fix.FixedLinksOnly = string.Join("\n", fixedLines);
            return fix;
        }

        // To add a site: write a class with its own FixLinkAsync and add it to this chain.
        // "??" means: if the left side gave null, try the right side.
        private static async Task<FixedLink?> FixLinkAsync(string link, HttpClient httpClient, JSONReader config, bool fromCommand)
        {
            return await Twitter.FixLinkAsync(link, httpClient, config.BaseUrl, config.EmbedServerUrl, fromCommand)
                ?? await Reddit.FixLinkAsync(link, httpClient, config.BaseUrl, config.EmbedServerUrl)
                ?? await Instagram.FixLinkAsync(link, httpClient, config.BaseUrl, config.EmbedServerUrl);
        }

        // public static async Task TiktokFunc (MessageCreatedEventArgs e, string message)
        // {

        //     if (message.Contains("tiktok"))
        //     {
        //         string filteredMessage = Links.FilterLinkFromMessage(message, "tiktok");
        //         string output = Links.TiktokLink(filteredMessage);

        //         output = Links.CheckIfSpoilerTag(output, message);

        //         await e.Message.RespondAsync(output);
        //     }
        // }

        // public static async Task PixivFunc (MessageCreatedEventArgs e, string message)
        // {

        //     if (message.Contains("pixiv"))
        //     {
        //         string filteredMessage = Links.FilterLinkFromMessage(message, "pixiv");
        //         string output = Links.PixivLink(filteredMessage);

        //         output = Links.CheckIfSpoilerTag(output, message);

        //         await e.Message.RespondAsync(output);
        //     }
        // }

    }
}
