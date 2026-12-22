using System.Linq;
using Cordyceps.Core;
using Xunit;

namespace Cordyceps.Tests
{
    /// <summary>
    /// gh_inspect(action='skill', topic=...) returns only the parts of the guide a task needs; without a
    /// topic it returns the whole guide exactly as before. Core/SkillTopics.
    /// </summary>
    public class SkillTopicsTests
    {
        private const string Guide =
            "---\nname: x\ndescription: y\n---\n\n# Title\n\nThis skill is for Hyperceps 9.9.9.\n\n## Start here\n\nCORE TEXT\n\n"
            + "## Topic `outline`: reading\n\nOUTLINE TEXT\n\n"
            + "## Topic `batch`: changes\n\nBATCH TEXT\n\n"
            + "## Topic `trees`: trees\n\nTREES TEXT\n\n"
            + "## Topic `sweep`: sweeps\n\nSWEEP TEXT\n\n"
            + "## Topic `scripts`: scripts\n\nSCRIPTS TEXT\n";

        private static string Answer(string topic)
        {
            var text = SkillTopics.ForAgent(Guide, topic, out var error);
            Assert.Null(error);
            return text;
        }

        [Fact]
        public void Split_GivesTheCoreThenEachTopic_AndTheWholeBody()
        {
            var body = SkillText.Body(Guide);
            var parts = SkillTopics.Split(body);
            Assert.Equal(new[] { "core", "outline", "batch", "trees", "sweep", "scripts" }, parts.Select(p => p.Key));
            Assert.Equal(body, string.Concat(parts.Select(p => p.Value)));
            Assert.Contains("This skill is for Hyperceps 9.9.9.", parts[0].Value);
            Assert.StartsWith("## Topic `batch`", parts[2].Value);
        }

        [Fact]
        public void Split_WorksWithWindowsLineEndings()
        {
            var parts = SkillTopics.Split(SkillText.Body(Guide.Replace("\n", "\r\n")));
            Assert.Equal(6, parts.Count);
            Assert.Equal("trees", parts[3].Key);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("all")]
        [InlineData("read,all")]
        public void NoTopicOrAll_IsTheWholeGuide_AsBefore(string topic)
        {
            Assert.Equal(SkillText.ForAgent(Guide), Answer(topic));
        }

        [Fact]
        public void Read_IsTheCoreAndTheOutline()
        {
            var text = Answer("read");
            Assert.StartsWith("The Hyperceps guide (from the plugin): core, outline.", text);
            Assert.Contains("CORE TEXT", text);
            Assert.Contains("OUTLINE TEXT", text);
            Assert.DoesNotContain("BATCH TEXT", text);
            Assert.Contains("This skill is for Hyperceps 9.9.9.", text);
        }

        [Fact]
        public void Edit_AddsBatchAndTrees_InTheGuidesOrder()
        {
            var text = Answer("edit");
            Assert.StartsWith("The Hyperceps guide (from the plugin): core, outline, batch, trees.", text);
            Assert.True(text.IndexOf("CORE") < text.IndexOf("OUTLINE") && text.IndexOf("OUTLINE") < text.IndexOf("BATCH")
                        && text.IndexOf("BATCH") < text.IndexOf("TREES"));
            Assert.DoesNotContain("SWEEP TEXT", text);
            Assert.DoesNotContain("SCRIPTS TEXT", text);
        }

        [Theory]
        [InlineData("edit,scripts")]
        [InlineData("scripts, edit")]
        [InlineData("EDIT + Scripts")]
        [InlineData("[\"edit\", \"scripts\"]")]
        [InlineData("edit,scripts,core,batch")]
        public void SeveralNames_AreOneSetInTheGuidesOrder_WrittenAnyWay(string topic)
        {
            var text = Answer(topic);
            Assert.StartsWith("The Hyperceps guide (from the plugin): core, outline, batch, trees, scripts.", text);
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(text, "BATCH TEXT"));
            Assert.DoesNotContain("SWEEP TEXT", text);
        }

        [Fact]
        public void SingleTopics_LeaveOutTheCore()
        {
            var text = Answer("batch,trees");
            Assert.StartsWith("The Hyperceps guide (from the plugin): batch, trees.", text);
            Assert.DoesNotContain("CORE TEXT", text);
            Assert.Contains("TREES TEXT", text);
        }

        [Fact]
        public void AnUnknownName_ReturnsNothing_AndSaysWhatWorks()
        {
            var text = SkillTopics.ForAgent(Guide, "trees,colours", out var error);
            Assert.Null(text);
            Assert.Contains("'colours'", error);
            Assert.Contains("'read'", error);
            Assert.Contains("'edit'", error);
            Assert.Contains("core, outline, batch, trees, sweep, scripts", error);
            Assert.DoesNotContain("'trees'", error);
        }

        [Fact]
        public void AGuideWithoutTopics_GivesItsCoreForABundle_AndRefusesMissingTopics()
        {
            const string plain = "---\nname: x\n---\n\n# Title\n\nONLY TEXT\n";
            var read = SkillTopics.ForAgent(plain, "read", out var error);
            Assert.Null(error);
            Assert.Contains("ONLY TEXT", read);
            Assert.Null(SkillTopics.ForAgent(plain, "outline", out error));
            Assert.Contains("'outline'", error);
        }

        [Fact]
        public void NoSkillText_IsNull()
        {
            Assert.Null(SkillTopics.ForAgent(null, "read", out var error));
            Assert.Null(error);
        }

        [Fact]
        public void TheBundles_NameOnlyPartsTheShippedGuideHas()
        {
            var shipped = SkillTopics.Split(SkillText.Body(SkillText.LoadEmbedded(typeof(SkillText).Assembly)))
                .Select(p => p.Key).ToList();
            foreach (var bundle in SkillTopics.Bundles)
                Assert.All(bundle.Value, part => Assert.Contains(part, shipped));
            Assert.DoesNotContain(SkillTopics.AllName, shipped);
            Assert.All(SkillTopics.Bundles.Keys, name => Assert.DoesNotContain(name, shipped));
        }

        [Theory]
        [InlineData("read")]
        [InlineData("edit")]
        public void TheShippedBundles_CarryTheVersionLine(string topic)
        {
            var text = SkillTopics.ForAgent(SkillText.LoadEmbedded(typeof(SkillText).Assembly), topic, out var error);
            Assert.Null(error);
            Assert.Contains(SkillPairing.SkillVersionLine, text);
        }
    }
}
