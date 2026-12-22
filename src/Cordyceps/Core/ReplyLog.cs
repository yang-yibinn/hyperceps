using System.Text.RegularExpressions;

namespace Cordyceps.Core
{
    /// <summary>
    /// One line in the plugin's log for each tool reply: the tool, its action (and, for the guide, its
    /// topic), the reply's length and how long it took. Claude Desktop keeps no transcript the owner
    /// can read, and the log held only tool names, so whether a Desktop agent read the guide, and how
    /// much of it, was unknown in the Dec 18, 2026 runs. tests/reply_log.py reads these lines for every
    /// client. Only names and sizes are logged, never arguments or reply text.
    /// </summary>
    public static class ReplyLog
    {
        /// <summary>The start of every reply line, which tests/reply_log.py looks for.</summary>
        public const string Prefix = "Tool reply: ";

        // Agent-given names are logged only when they look like names.
        private static readonly Regex NameLike = new Regex(@"^[a-z0-9_,\- ]{1,40}$");

        /// <summary>"Tool reply: gh_inspect skill (topic read): 6986 characters, 3 ms".</summary>
        public static string Line(string tool, string action, string topic, int replyChars, long milliseconds)
        {
            var a = Name(action);
            var t = Name(topic);
            var what = (tool ?? "?") + (a != null ? " " + a : "") + (a == "skill" && t != null ? $" (topic {t})" : "");
            return $"{Prefix}{what}: {replyChars} characters, {milliseconds} ms";
        }

        /// <summary>The value in lower case when it looks like a name, "?" when it doesn't, null when empty.</summary>
        internal static string Name(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var v = value.Trim().ToLowerInvariant();
            return NameLike.IsMatch(v) ? v : "?";
        }
    }
}
