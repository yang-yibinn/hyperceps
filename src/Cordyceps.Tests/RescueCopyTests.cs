using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cordyceps.Core;
using Xunit;

namespace Cordyceps.Tests
{
    /// <summary>Where a rescue copy goes, its name, and the time limit on writing it (Core/RescueCopy).</summary>
    public class RescueCopyTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 22, 21, 5, 9);

        [Theory]
        [InlineData(@"C:\work\TOWER A.gh", "TOWER A*", "TOWER A RESCUE 2026-12-22 21-05-09.gh")]
        [InlineData(@"C:\work\tower.ghx", "tower", "tower RESCUE 2026-12-22 21-05-09.gh")]
        [InlineData(null, "Unnamed 3*", "Unnamed 3 RESCUE 2026-12-22 21-05-09.gh")]
        [InlineData("", "", "Unnamed RESCUE 2026-12-22 21-05-09.gh")]
        [InlineData(null, "a/b: c", "a_b_ c RESCUE 2026-12-22 21-05-09.gh")]
        [InlineData(@"C:\work\TOWER RESCUE 2026-12-01 08-00-00.gh", "", "TOWER RESCUE 2026-12-22 21-05-09.gh")]
        [InlineData(@"C:\work\TOWER RESCUE 2026-12-01 08-00-00 (2).gh", "", "TOWER RESCUE 2026-12-22 21-05-09.gh")]
        public void TheName_SaysWhatItIs_AndWhen(string file, string display, string expected)
        {
            Assert.Equal(expected, RescueCopy.FileName(file, display, Now));
        }

        [Fact]
        public void AVeryLongName_IsCut()
        {
            Assert.InRange(RescueCopy.FileName(null, new string('x', 400), Now).Length, 100, 160);
        }

        [Fact]
        public void ItGoesBesideTheDefinition_ThenToDocuments()
        {
            Assert.Equal(new[] { @"C:\work", Path.Combine(@"C:\docs", RescueCopy.FolderName) }, RescueCopy.Folders(@"C:\work\a.gh", @"C:\docs"));
            Assert.Equal(new[] { Path.Combine(@"C:\docs", RescueCopy.FolderName) }, RescueCopy.Folders(null, @"C:\docs"));
        }

        [Fact]
        public void ItNeverTakesAnExistingFilesName()
        {
            var taken = new HashSet<string> { Path.Combine("f", "a.gh"), Path.Combine("f", "a (2).gh") };
            Assert.Equal(Path.Combine("f", "a (3).gh"), RescueCopy.FreePath("f", "a.gh", taken.Contains));
            Assert.Equal(Path.Combine("f", "b.gh"), RescueCopy.FreePath("f", "b.gh", taken.Contains));
        }

        [Fact]
        public void Writing_StopsWaitingAtTheLimit()
        {
            using var never = new ManualResetEventSlim();
            Assert.False(RescueCopy.RunWithLimit(() => never.Wait(), TimeSpan.FromMilliseconds(50)));
            never.Set();
        }

        [Fact]
        public void Writing_PassesOnItsResultAndItsError()
        {
            int ran = 0;
            Assert.True(RescueCopy.RunWithLimit(() => ran++, TimeSpan.FromSeconds(10)));
            Assert.Equal(1, ran);
            var ex = Assert.Throws<IOException>(() => RescueCopy.RunWithLimit(() => throw new IOException("disk full"), TimeSpan.FromSeconds(10)));
            Assert.Equal("disk full", ex.Message);
        }

        [Fact]
        public void WhenStuck_TheUserIsWarnedAboutOpeningIt()
        {
            Assert.Contains("turn the solver off", RescueCopy.Next(true));
            Assert.DoesNotContain("solver", RescueCopy.Next(false));
            Assert.All(new[] { true, false }, stuck => Assert.Contains("Rhino model", RescueCopy.Next(stuck)));
        }
    }
}
