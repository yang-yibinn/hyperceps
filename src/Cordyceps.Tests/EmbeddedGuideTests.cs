using Cordyceps.Core;
using Xunit;

namespace Cordyceps.Tests
{
    public class EmbeddedGuideTests
    {
        private static string Guide => SkillText.Body(SkillText.LoadEmbedded(typeof(SkillText).Assembly))
            .Replace("\r\n", "\n");

        [Fact]
        public void InstalledCopyPointsToThePluginWithoutRequestingASecondRead()
        {
            Assert.Contains("If you read this through `gh_inspect(action='skill')` or `gh://skill`, you're ready", Guide);
            Assert.Contains("before canvas work, even at the same version", Guide);
            Assert.Contains("Skip the guide for a connection check alone", Guide);
        }

        [Fact]
        public void UngroupedAloneIncludesLooseObjectsAndNetworks()
        {
            Assert.Contains("group='ungrouped' alone", ServerNote.Body);
            Assert.Contains("Combining them repeats the network", Guide);
            Assert.Contains("`unconnected`", Guide);
        }

        [Fact]
        public void CheckerExamplesUseACustomOutput()
        {
            Assert.Contains("omit the built-in 'out'", ServerNote.Body);
            Assert.Contains("`out` at index 0", Guide);
            Assert.Contains("checker.report", Guide);
            Assert.DoesNotContain("checker.out", Guide);
        }

        [Fact]
        public void ResultChecksDistinguishCompletedWorkFromUnresolvedProblems()
        {
            Assert.Contains("Skip a repeat outline", Guide);
            Assert.Contains("new or changed problems", Guide);
            Assert.Contains("deferred restore solve", Guide);
            Assert.Contains("whole-canvas check", Guide);
            Assert.Contains("detailed component states", Guide);
            Assert.Contains("`category=`", Guide);
        }
    }
}
