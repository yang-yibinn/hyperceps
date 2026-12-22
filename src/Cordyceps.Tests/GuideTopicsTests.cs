using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Cordyceps.Core;
using Xunit;

namespace Cordyceps.Tests
{
    /// <summary>
    /// The guide (skills/hyperceps/SKILL.md) is a short core, "Start here", followed by topics, each
    /// headed "## Topic `name`". These tests keep every rule in the part that needs it and keep each
    /// part within its budget. Measured on Dec 18, 2026: the whole guide (26,935 characters) arrived
    /// in Claude Code as about 12,000 tokens, and Codex showed its model only the first 1,300-1,600
    /// characters, so the core and its topic index come first.
    /// </summary>
    public class GuideTopicsTests
    {
        // Characters as gh_inspect(action='skill', topic=...) answers (preface included), counted with
        // Windows line endings.
        private const int CoreMax = 5000;    // topic='core': what every task reads
        private const int ReadMax = 7000;    // topic='read': core + outline
        private const int EditMax = 16000;   // topic='edit': core + outline + batch + trees
        private const int FullMax = 22000;   // the whole guide, gh_inspect(action='skill')
        private const int IndexWithin = 1500; // Codex read the first 1,300-1,600 characters

        private static readonly string[] TopicOrder = { "outline", "batch", "trees", "sweep", "scripts" };

        /// <summary>Key rules, by the part that must state them (whitespace is ignored when matching).</summary>
        public static IEnumerable<object[]> Rules()
        {
            var rules = new Dictionary<string, string[]>
            {
                ["core"] = new[]
                {
                    "Skip the guide for a connection check alone",
                    "Every call is a round trip",
                    "**one `gh_batch` call**",
                    "the single-step tool (`gh_canvas`, `gh_wire`)",
                    "Reserve `gh_inspect(action='status')` for detailed component states",
                    "`gh_inspect(action='settings'",
                    "Check `errors` alongside `settings` for partial results",
                    "`gh_inspect(action='tree'",
                    "`gh_document(action='sweep'",
                    "`edit` with only the changed passages",
                    "`gh_script(action='check')`",
                    "`solve=true`",
                    "`\"nudge\"`",
                    "the `rhino_*` tools are long",
                    "Combining them repeats the network",
                    "Skip a repeat outline",
                    "new or changed problems",
                    "whole-canvas check",
                    "as the `id` in **every** Hyperceps tool",
                    "Default nicknames are not unique",
                    "**Saving is the user's**",
                    "Never rename native components",
                    "never turn it on yourself without asking",
                    "waits up to 15 s",
                    "`gh_inspect(action='connection')`, which answers at once",
                    "keep each solve well under",
                    "`gh_document(action='rescue')` still saves a copy",
                    "`modal_inferred=true`",
                    "`authorDescription` and `authorProperties`",
                    "Hyperceps never changes a Thallus",
                    "Add selected objects to Thallus",
                },
                ["outline"] = new[]
                {
                    "(unnamed group 12ab34cd)",
                    "information, not a problem",
                    "up to 250 lines",
                    "`unconnected`",
                    "Real group names win",
                    "`PORT ← SOURCE` is a wire",
                },
                ["batch"] = new[]
                {
                    "not a dry run of it",
                    "only to try a few guessed type names or ports",
                    "a slider you just added, needs no sweep",
                    "Never set a slider by hand several times",
                    "Capitalised nicknames on the parameters at a block's edges",
                    "named in capitals after what it makes",
                    "Graft and flatten can't both be on one port",
                    "one panel, one value per line",
                    "Don't convert existing Graft/Flatten components or Text Splits",
                    "delete, disconnect, create, set, insert, wires, groups, then one solve",
                    "`insert` needs a wire that exists before the batch",
                    "matched loosely",
                    "`\"Curve/Line\"`",
                    "Offset Curve in Pufferfish",
                    "case is ignored only when that is unambiguous",
                    "Reducing a port count is refused while the port is wired",
                    "keeps the wire's place among the input's sources",
                    "takes that group's transparency too",
                    "Fix them all and resend the whole batch",
                    "`rolledBack: true`",
                    "`solved: false` with a warning: the solver is off",
                    "existing objects downstream whose messages changed",
                    "`createdMore`",
                    "Act on them in the next batch",
                    "Merge grows by itself",
                    "one Ctrl+Z reverts a whole batch",
                    "`gh_document` undo/redo stay disabled",
                    "`options.maxOperations`, up to 5,000",
                    "PAIRS 10 in 10 branches",
                },
                ["trees"] = new[]
                {
                    "Expected N×M results, got max(N, M)",
                    "Shift Paths",
                    "List Item `W` wrap",
                    "don't turn the solver on yourself",
                    "Maximum -> Graft Tree -> Larger Than.B",
                },
                ["sweep"] = new[]
                {
                    "whole-number slider with at most 20 steps",
                    "report the count without them",
                    "deferred restore solve",
                    "It is refused while the solver is off",
                    "A sweep stops after about 45 s",
                },
                ["scripts"] = new[]
                {
                    "Nothing is placed on the canvas or in its undo history",
                    "**Only read.**",
                    "tell the user. Make changes with `gh_batch`",
                    "`out` at index 0",
                    "the ports exist only after `configure`",
                    "Each `old` must occur exactly once",
                    "indentation matters",
                    "Avoid reading back code you wrote",
                    "`configure` adds the port to `RunScript`'s parameters itself",
                    "`info` returns the whole source too, so don't call both",
                    "one script per stage",
                    "inside a cluster editor",
                    "rewire it first",
                    "only closing Rhino ends it",
                    "Delete it when you are done",
                },
            };
            return rules.SelectMany(kv => kv.Value.Select(rule => new object[] { kv.Key, rule }));
        }

        [Theory]
        [MemberData(nameof(Rules))]
        public void EachRule_IsInThePartThatNeedsIt(string part, string rule)
        {
            var parts = Parts();
            Assert.True(parts.ContainsKey(part), $"the guide has no part '{part}'");
            Assert.True(Flat(parts[part]).Contains(Flat(rule)),
                $"'{rule}' should be in the guide's {part} part" + Where(parts, rule));
        }

        [Fact]
        public void TheTopics_AreTheOnesTheIndexNames_InThatOrder()
        {
            var parts = Parts();
            Assert.Equal(new[] { "core" }.Concat(TopicOrder), parts.Keys);
            var indexed = Regex.Matches(parts["core"], @"(?m)^- `([a-z]+)`:").Select(m => m.Groups[1].Value);
            Assert.Equal(TopicOrder, indexed);
        }

        [Fact]
        public void TheTopicIndex_ComesWithinTheFirstCharacters()
        {
            var served = Windows(Served());
            foreach (var topic in TopicOrder)
            {
                int at = served.IndexOf("- `" + topic + "`:", System.StringComparison.Ordinal);
                int end = served.IndexOf("\r\n", at, System.StringComparison.Ordinal);
                Assert.True(at > 0 && end <= IndexWithin,
                    $"the index entry for '{topic}' should end within the first {IndexWithin} characters; it ends at {end}");
            }
        }

        [Fact]
        public void EachAnswer_StaysWithinItsBudget()
        {
            AssertWithin("topic='core'", Topic("core"), CoreMax);
            AssertWithin("topic='read' (core + outline)", Topic("read"), ReadMax);
            AssertWithin("topic='edit' (core + outline + batch + trees)", Topic("edit"), EditMax);
            AssertWithin("the whole guide", Served(), FullMax);
        }

        private static string Topic(string topic)
        {
            var text = SkillTopics.ForAgent(Embedded(), topic, out var error);
            Assert.Null(error);
            return text;
        }

        [Fact]
        public void TheParts_MakeUpTheWholeGuide()
        {
            var body = Normalize(SkillText.Body(Embedded()));
            Assert.Equal(body, string.Concat(Parts().Values));
        }

        private static void AssertWithin(string what, string text, int max)
        {
            int length = Windows(text).Length;
            Assert.True(length <= max, $"{what} is {length} characters with Windows line endings; keep it at most {max}");
        }

        private static string Embedded() => SkillText.LoadEmbedded(typeof(SkillText).Assembly);

        private static string Served() => SkillText.ForAgent(Embedded());

        /// <summary>The guide's body split at its topic headings: "core" first, then each topic by name.</summary>
        private static Dictionary<string, string> Parts()
        {
            var parts = new Dictionary<string, string>();
            foreach (var part in SkillTopics.Split(Normalize(SkillText.Body(Embedded()))))
                parts[part.Key] = part.Value;
            return parts;
        }

        private static string Where(Dictionary<string, string> parts, string rule)
        {
            var found = parts.Where(kv => Flat(kv.Value).Contains(Flat(rule))).Select(kv => kv.Key).ToList();
            return found.Count == 0 ? " (it is in no part)" : $" (it is in: {string.Join(", ", found)})";
        }

        private static string Normalize(string text) => text.Replace("\r\n", "\n");

        private static string Windows(string text) => Normalize(text).Replace("\n", "\r\n");

        private static string Flat(string text) => Regex.Replace(text, @"\s+", " ");
    }
}
