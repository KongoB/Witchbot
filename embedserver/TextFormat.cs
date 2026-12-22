using System.Net;

namespace embedserver
{
    /// <summary>Small text helpers shared by all sites.</summary>
    public static class TextFormat
    {
        // Discord collapses "<br><br>"; the invisible hair spaces (\u200A) keep the blank line.
        public const string LineBreak = "<br>\u200A\u200A";
        public const string BlankLine = "<br>\u200A\u200A<br>";

        /// <summary>Makes text safe to put inside HTML.</summary>
        public static string Html(string s) => WebUtility.HtmlEncode(s);

        /// <summary>1234 -> "1.2K"</summary>
        public static string Count(int n) =>
            n >= 1_000_000 ? (n / 1_000_000.0).ToString("0.#") + "M"
            : n >= 1_000 ? (n / 1_000.0).ToString("0.#") + "K"
            : n.ToString();

        public static string Truncate(string s, int max) =>
            s.Length <= max ? s : s.Substring(0, max - 1) + "…";
    }
}
