using System.Text.RegularExpressions;

namespace vxtwitterbot.Functions
{
    public class Sites
    {

        public static async Task<TwitterFix?> TwitterFunc(string message, HttpClient httpClient, string baseUrl, string embedServerUrl)
        {

            if (message.Contains("twitter") || message.Contains("x.com"))
            {
                MatchCollection? filteredLinks = Links.FilterLinkFromMessage(message, "twitter");


                if (Links.CheckIfLinkHasBrackets(message) || filteredLinks == null || filteredLinks.Count == 0)
                {
                    return null;
                }

                TwitterFix? fix = await Links.ProcessTwitterLinks(filteredLinks, httpClient, baseUrl, embedServerUrl);

                if (fix == null || string.IsNullOrEmpty(fix.Content))
                {
                    return null;
                }

                fix.Content = Links.CheckIfSpoilerTag(fix.Content, message);

                return fix;

            }
            return null;
        }

        

        // public static async Task RedditFunc (MessageCreatedEventArgs e, string message)
        // {

        //     if (message.Contains("reddit"))
        //     {
        //         string filteredMessage = Links.FilterLinkFromMessage(message, "reddit");
        //         string output = Links.RedditLink(filteredMessage);

        //         output = Links.CheckIfSpoilerTag(output, message);

        //         await e.Message.RespondAsync(output);
                
        //     }
        // }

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
