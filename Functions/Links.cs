using System.Text.RegularExpressions;
using System.Text.Json;


namespace vxtwitterbot.Functions
{
    public class Links
    {
        // Any web address. Stops at spaces and at the characters Discord uses around links: < > | ]
        private static readonly Regex AnyLink = new(@"https?://[^\s<>|\]]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>Every link in a message, in the order they were written, without the punctuation around them.</summary>
        public static List<string> FindLinks(string message)
        {
            return AnyLink.Matches(message).Select(m => TrimPunctuation(m.Value)).ToList();
        }

        private static string TrimPunctuation(string url)
        {
            while (true)
            {
                string trimmed = url.TrimEnd('.', ',', '!', '?', ':', ';', '"', '\'', '*');

                // "(see https://example.com)" ends in a bracket that isn't part of the link,
                // but "https://en.wikipedia.org/wiki/Witch_(film)" does own its bracket.
                if (trimmed.EndsWith(')') && trimmed.Count(c => c == ')') > trimmed.Count(c => c == '('))
                    trimmed = trimmed[..^1];

                if (trimmed.Length == url.Length) return url;
                url = trimmed;
            }
        }

        // Patterns for sites that aren't supported yet.
        public static MatchCollection? FilterLinkFromMessage(string message, string platform)
        {
            string pattern = "invalid";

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

        /// <summary>Asks the embedserver something and reads the JSON answer. Returns null on any problem (never throws).</summary>
        public static async Task<T?> GetJsonAsync<T>(HttpClient httpClient, string url) where T : class
        {
            try
            {
                using var response = await httpClient.GetAsync(url);
                if (!response.IsSuccessStatusCode) return null;

                string json = await response.Content.ReadAsStringAsync();
                return JsonSerializer.Deserialize<T>(json);
            }
            catch (Exception e)
            {
                Console.WriteLine($"Request to embedserver failed ({url}): {e.Message}");
                return null;
            }
        }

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

        /// <summary>Two "||" anywhere in the message means the user spoilered it, so we spoiler everything we post.</summary>
        public static bool IsSpoilered(string message)
        {
            int first = message.IndexOf("||");
            return first != -1 && message.IndexOf("||", first + 2) != -1;
        }

    }

    /// <summary>One link that a site knows how to improve.</summary>
    public class FixedLink
    {
        public string Url { get; set; } = "";          // the link on our own domain
        public bool Nsfw { get; set; }
        public string? PrepareUrl { get; set; }        // set when the embedserver still has to build or download something
    }

    /// <summary>What the bot should post for a whole message.</summary>
    public class LinkFix
    {
        public string Content { get; set; } = "";          // every link, for when we hide the original's previews
        public string FixedLinksOnly { get; set; } = "";   // for when we can't, so nothing shows up twice
        public List<string> PrepareUrls { get; set; } = new();
    }
}
