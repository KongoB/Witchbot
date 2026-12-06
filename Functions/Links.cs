using System.Text.RegularExpressions;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.Json;


namespace vxtwitterbot.Functions
{
    public class Links
    {
        public static MatchCollection? FilterLinkFromMessage(string message, string platform)
        {
            string pattern = "invalid";

            if (platform == "twitter")
            {
                pattern = @"https?://(?:x|twitter).com/([^/]+)/status/(\d+)";
            }
            if (platform == "reddit")
            {
                pattern = @"(https?://)?(\w+)?\.?(reddit\.com/|redd\.it/)(r/\w+/)?(?:s|comments/)?(\w+)/(\w+)";
            }
            if (platform == "tiktok")
            {
                pattern = @"^.*https:\/\/(?:m|www|vm)?\.?tiktok\.com\/((?:.*\b(?:(?:usr|v|embed|user|video)\/|\?shareId=|\&item_id=)(\d+))|\w+)";
            }
            if (platform == "pixiv")
            {
                pattern = @"https?://?(\w+)?\.?pixiv\.net\/(?:[a-z]{2}\/)?artworks\/\d+";
            }

            if (pattern == "invalid")
            {
                return null;
            }

            Regex regex = new Regex(pattern);

            MatchCollection match = regex.Matches(message);

            return match;
        }

        public static async Task<TwitterFix?> ProcessTwitterLinks(MatchCollection match, HttpClient httpClient, string baseUrl, string embedServerUrl)
        {
            var fix = new TwitterFix();
            var lines = new List<string>();
            bool hasVideo = false;

            foreach (Match link in match)
            {
                string username = link.Groups[1].Value;
                string tweetId = link.Groups[2].Value;

                var response = await httpClient.GetAsync($"{embedServerUrl}/check/{username}/{tweetId}");
                string json = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<CheckResponseForTweetVideo>(json);

                bool linkHasVideo = result?.HasVideo ?? false;
                hasVideo = hasVideo || linkHasVideo;

                if (linkHasVideo)
                {
                    lines.Add($"{baseUrl}/{username}/status/{tweetId}");
                    if (result?.IsGif ?? false) fix.GifIds.Add(tweetId);
                }
                else
                {
                    lines.Add(link.Groups[0].Value);
                }
            }

            if (!hasVideo) return null;

            fix.Content = string.Join("\n", lines);
            return fix;
        }


        // public static string RedditLink(string link)
        // {

        //     string xRedditLink = link.Replace("reddit.com", "rxddit.com");

        //     xRedditLink += ("\nDue to limitations with Reddit, videos might be without audio.");

        //     return xRedditLink;
        // }

        // public static string TiktokLink(string link)
        // {
        //     string xProcessTwitterLinks = link.Replace("tiktok.com", "tiktxk.com");

        //     return xProcessTwitterLinks;
        // }

        // public static string PixivLink(string link)
        // {
        //     string xPixivLink = link.Replace("pixiv.net", "phixiv.net");

        //     return xPixivLink;
        // }

        public static bool CheckIfLinkHasBrackets(string message)
        {
            if (message.Contains("<https://"))
            {
                return true;
            }
            else
            {
                return false;
            }
        }

        public static string CheckIfSpoilerTag(string links, string message)
        {
            bool containsSpoilers = message.Contains("||") && message.IndexOf("||", message.IndexOf("||") + 1) != -1;

            if (containsSpoilers)
            {
                return "||" + links + "||";
            }
            else
            {
                return links;
            }

        }

    }

    public class CheckResponseForTweetVideo
    {
        [JsonPropertyName("has_video")]
        public bool HasVideo { get; set; }

        [JsonPropertyName("is_gif")]
        public bool IsGif { get; set; }
    }

    /// <summary>What the bot should post for a message containing tweet links.</summary>
    public class TwitterFix
    {
        public string Content { get; set; } = "";
        public List<string> GifIds { get; set; } = new();   // gifs that still have to be transcoded
    }


}
