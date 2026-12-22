using Cordyceps.Core;
using Xunit;

namespace Cordyceps.Tests
{
    /// <summary>recompute says when it pushed data through Data Dams, and nothing when there are none (Core/DataDamNote).</summary>
    public class DataDamNoteTests
    {
        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void WithoutDams_ThereIsNoLine(int dams)
        {
            Assert.Null(DataDamNote.ForRecompute(dams));
        }

        [Fact]
        public void OneDam_IsSingular()
        {
            var line = DataDamNote.ForRecompute(1);
            Assert.StartsWith("Released 1 Data Dam: everything after it now uses the current data.", line);
            Assert.EndsWith("Tell the user if they didn't ask for that.", line);
        }

        [Fact]
        public void SeveralDams_AreCounted()
        {
            Assert.StartsWith("Released 3 Data Dams: everything after them now uses the current data.", DataDamNote.ForRecompute(3));
        }
    }
}
