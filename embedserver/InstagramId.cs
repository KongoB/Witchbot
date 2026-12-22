using System.Globalization;
using System.Text.RegularExpressions;

namespace embedserver
{
    /// <summary>
    /// Discord only accepts all-digit status IDs, and all sites share the same status routes.
    /// An Instagram code ("fA9uwTtkSN") is a base-64 number, so we convert it to an ordinary number.
    /// That number can be as long as a tweet ID, so we pad it to 19 digits and put an 8 in front.
    /// The result is always 20 digits, while tweet and Reddit IDs have at most 19.
    /// </summary>
    public static class InstagramId
    {
        private const string Characters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";
        private static readonly UInt128 MaxPostNumber = 9_999_999_999_999_999_999;   // 19 digits

        // A code never starts with "A", because that is the zero of this number system.
        private static readonly Regex CodePattern = new("^[B-Za-z0-9_-][A-Za-z0-9_-]{1,11}$", RegexOptions.Compiled);

        /// <summary>"fA9uwTtkSN" -> "80558717847597368461". Returns null if the code isn't valid.</summary>
        public static string? ToStatusId(string code)
        {
            if (!CodePattern.IsMatch(code)) return null;

            UInt128 number = 0;
            foreach (char c in code) number = number * 64 + (UInt128)Characters.IndexOf(c);
            if (number > MaxPostNumber) return null;

            return "8" + number.ToString(CultureInfo.InvariantCulture).PadLeft(19, '0');
        }

        /// <summary>The reverse. Returns false for anything that isn't one of our Instagram status IDs.</summary>
        public static bool TryToCode(string statusId, out string code)
        {
            code = "";
            if (statusId.Length != 20 || statusId[0] != '8') return false;
            if (!UInt128.TryParse(statusId.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out UInt128 number)) return false;

            while (number > 0)
            {
                code = Characters[(int)(number % 64)] + code;
                number /= 64;
            }
            return CodePattern.IsMatch(code);
        }
    }
}
