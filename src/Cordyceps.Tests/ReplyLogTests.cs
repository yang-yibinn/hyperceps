using Cordyceps.Core;
using Xunit;

namespace Cordyceps.Tests
{
    /// <summary>The plugin logs each reply's tool, action, guide topic and size, never its text (Core/ReplyLog).</summary>
    public class ReplyLogTests
    {
        [Fact]
        public void TheLine_NamesTheToolActionTopicAndSize()
        {
            Assert.Equal("Tool reply: gh_inspect skill (topic read): 6986 characters, 3 ms",
                ReplyLog.Line("gh_inspect", "skill", "read", 6986, 3));
            Assert.Equal("Tool reply: gh_inspect skill (topic edit,scripts): 19239 characters, 1 ms",
                ReplyLog.Line("gh_inspect", "Skill", " Edit,Scripts ", 19239, 1));
        }

        [Fact]
        public void ATopicIsShownOnlyForTheGuide_AndNoActionIsLeftOut()
        {
            Assert.Equal("Tool reply: gh_canvas outline: 1688 characters, 40 ms", ReplyLog.Line("gh_canvas", "outline", "read", 1688, 40));
            Assert.Equal("Tool reply: gh_batch: 912 characters, 300 ms", ReplyLog.Line("gh_batch", null, null, 912, 300));
            Assert.Equal("Tool reply: gh_inspect skill: 20920 characters, 2 ms", ReplyLog.Line("gh_inspect", "skill", "", 20920, 2));
        }

        [Theory]
        [InlineData("C:\\Users\\someone\\project.gh")]
        [InlineData("outline; drop table")]
        [InlineData("a very long action name that goes on and on past forty characters")]
        public void ValuesThatDontLookLikeNames_AreNotLogged(string value)
        {
            var line = ReplyLog.Line("gh_inspect", value, null, 10, 0);
            Assert.Equal("Tool reply: gh_inspect ?: 10 characters, 0 ms", line);
            Assert.Equal("Tool reply: gh_inspect skill (topic ?): 10 characters, 0 ms", ReplyLog.Line("gh_inspect", "skill", value, 10, 0));
        }
    }
}
