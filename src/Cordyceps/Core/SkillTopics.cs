using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Cordyceps.Core
{
    /// <summary>
    /// Parts of the built-in guide, for <c>gh_inspect(action='skill', topic='...')</c>.
    ///
    /// <para>SKILL.md is a core (everything before the first <c>## Topic `name`</c> heading) followed by
    /// topics. An agent loads the core and the topics its task needs in one call: <c>read</c> for
    /// questions, <c>edit</c> before changes. Without a topic, or with <c>all</c>, the whole guide comes
    /// back exactly as before (<see cref="SkillText.ForAgent"/>). Measured on Dec 18, 2026: the whole
    /// guide reached Claude Code as about 12,000 tokens, re-read on every later turn, while a read-only
    /// task used only the core and the outline notes.</para>
    /// </summary>
    public static class SkillTopics
    {
        /// <summary>The part before the first topic: what every task needs.</summary>
        public const string CoreName = "core";

        /// <summary>The whole guide, as <c>gh_inspect(action='skill')</c> without a topic.</summary>
        public const string AllName = "all";

        /// <summary>What a task needs before it starts: <c>read</c> for questions, <c>edit</c> for changes.</summary>
        public static readonly IReadOnlyDictionary<string, string[]> Bundles = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["read"] = new[] { CoreName, "outline" },
            ["edit"] = new[] { CoreName, "outline", "batch", "trees" },
        };

        private static readonly Regex TopicStart = new Regex(@"(?m)^(?=## Topic `[a-z]+`)");
        private static readonly Regex TopicName = new Regex(@"^## Topic `([a-z]+)`");
        private static readonly char[] Separators = { ',', ';', '+', ' ', '\t', '\r', '\n' };
        private static readonly char[] Wrappers = { '[', ']', '"', '\'', '`' };

        /// <summary>
        /// The guide's body (no front matter) in parts, in order: "core" first, then each topic named by
        /// its heading. The parts put together are the body, unchanged.
        /// </summary>
        public static IReadOnlyList<KeyValuePair<string, string>> Split(string body)
        {
            var parts = new List<KeyValuePair<string, string>>();
            if (body == null) return parts;
            var pieces = TopicStart.Split(body);
            parts.Add(new KeyValuePair<string, string>(CoreName, pieces[0]));
            foreach (var piece in pieces.Skip(1))
                parts.Add(new KeyValuePair<string, string>(TopicName.Match(piece).Groups[1].Value, piece));
            return parts;
        }

        /// <summary>
        /// The parts a topic value asks for, in the guide's order. Names are bundles (<c>read</c>,
        /// <c>edit</c>), parts, or <c>all</c>, separated by commas (a JSON list works too), any case.
        /// Returns null for the whole guide (no names, or <c>all</c>), or null with
        /// <paramref name="error"/> set when a name is unknown.
        /// </summary>
        public static IReadOnlyList<string> Choose(string topic, IReadOnlyList<string> available, out string error)
        {
            error = null;
            var names = (topic ?? "").Split(Separators, StringSplitOptions.RemoveEmptyEntries)
                .Select(n => n.Trim(Wrappers).ToLowerInvariant())
                .Where(n => n.Length > 0)
                .ToList();
            if (names.Count == 0 || names.Contains(AllName)) return null;

            var wanted = new HashSet<string>(StringComparer.Ordinal);
            var unknown = new List<string>();
            foreach (var name in names)
            {
                if (Bundles.TryGetValue(name, out var members))
                    wanted.UnionWith(members.Where(available.Contains));
                else if (available.Contains(name))
                    wanted.Add(name);
                else
                    unknown.Add(name);
            }

            if (unknown.Count > 0)
            {
                error = $"Unknown topic {string.Join(", ", unknown.Select(n => "'" + n + "'"))}. "
                    + "Use 'read' (core + outline) or 'edit' (core + outline + batch + trees), any of "
                    + string.Join(", ", available) + ", several separated by commas ('edit,scripts'), "
                    + "or 'all' for the whole guide.";
                return null;
            }
            return available.Where(wanted.Contains).ToList();
        }

        /// <summary>
        /// What <c>gh_inspect(action='skill', topic=...)</c> returns: a one-line preface naming the parts,
        /// then those parts. Without a topic, or with <c>all</c>, the whole guide as
        /// <see cref="SkillText.ForAgent"/> gives it. Null when there is no skill text, or with
        /// <paramref name="error"/> set when a topic name is unknown.
        /// </summary>
        public static string ForAgent(string skillMarkdown, string topic, out string error)
        {
            error = null;
            var body = SkillText.Body(skillMarkdown);
            if (string.IsNullOrWhiteSpace(body)) return null;

            var parts = Split(body);
            var chosen = Choose(topic, parts.Select(p => p.Key).ToList(), out error);
            if (error != null) return null;
            if (chosen == null) return SkillText.ForAgent(skillMarkdown);

            return Preface(chosen) + "\n\n"
                + string.Concat(parts.Where(p => chosen.Contains(p.Key)).Select(p => p.Value));
        }

        /// <summary>The line put before the chosen parts.</summary>
        public static string Preface(IEnumerable<string> parts)
            => "The Hyperceps guide (from the plugin): " + string.Join(", ", parts)
               + ". Read it once: it stays in this conversation.";
    }
}
