using System.Text.RegularExpressions;

namespace embedserver
{
    /// <summary>
    /// Discord only accepts all-digit status IDs, but for a translated tweet we also have to remember the language.
    /// So we turn its two letters into numbers (a = 01, b = 02 ... z = 26) and put them in front of the tweet ID:
    /// "en" + 1234 -> 7 0514 0000000000000001234. Always 24 digits starting with 7, which no other site uses.
    /// </summary>
    public static class TranslatedTweetId
    {
        private static readonly Regex LanguagePattern = new("^[a-z]{2}$", RegexOptions.Compiled);

        /// <summary>Returns the language in lower case, or "" when it isn't a two-letter code.</summary>
        public static string CleanLanguage(string? language)
        {
            language = (language ?? "").Trim().ToLowerInvariant();
            return LanguagePattern.IsMatch(language) ? language : "";
        }

        public static string ToStatusId(string tweetId, string language) =>
            $"7{language[0] - 'a' + 1:00}{language[1] - 'a' + 1:00}{tweetId.PadLeft(19, '0')}";

        /// <summary>The reverse. Returns false for anything that isn't one of our translated tweet IDs.</summary>
        public static bool TryParse(string statusId, out string tweetId, out string language)
        {
            tweetId = language = "";
            if (statusId.Length != 24 || statusId[0] != '7' || !statusId.All(char.IsAsciiDigit)) return false;

            char first = (char)('a' + int.Parse(statusId.Substring(1, 2)) - 1);
            char second = (char)('a' + int.Parse(statusId.Substring(3, 2)) - 1);
            language = CleanLanguage($"{first}{second}");
            tweetId = statusId.Substring(5).TrimStart('0');
            return language.Length == 2 && tweetId.Length > 0;
        }
    }
}
