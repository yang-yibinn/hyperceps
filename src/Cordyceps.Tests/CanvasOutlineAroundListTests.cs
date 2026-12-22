using System.Linq;
using Cordyceps.Core.Outline;
using Newtonsoft.Json.Linq;
using Xunit;
using Canvas = Cordyceps.Tests.CanvasOutlineTests.Canvas;

namespace Cordyceps.Tests
{
    /// <summary>outline with a list of ids: one view around several objects.</summary>
    public class CanvasOutlineAroundListTests
    {
        [Fact]
        public void NearbyObjects_ShareOneView_AndAreShownOnce()
        {
            var c = new Canvas();
            var chain = Enumerable.Range(0, 6).Select(i => c.Node("Number", $"N{i}", OutlineKind.Parameter, x: i * 100)).ToList();
            for (int i = 0; i < 5; i++)
                c.Wire(chain[i], null, chain[i + 1], null);

            var o = CanvasOutline.Around(c.Build(), new[] { chain[3], chain[2] }, 1);
            var lines = CanvasOutlineTests.Lines(o["objects"]);
            Assert.True((bool)o["success"]);
            Assert.Equal(new[] { "N3", "N2" }, CanvasOutlineTests.Lines(o["around"]));
            Assert.Equal(4, lines.Count); // N1 to N4: N2 and N3 are near each other but listed once
            Assert.Equal(new[] { chain[2].ShortId, chain[3].ShortId },
                lines.Where(l => l.StartsWith("* ")).Select(l => l.Substring(2, 8)));
            Assert.StartsWith(chain[1].ShortId, lines[0]);
            Assert.Equal("N0", (string)o["fedFrom"]);
            Assert.Equal("N5", (string)o["feeds"]);
        }

        [Fact]
        public void PartsWithoutAWireBetweenThem_AreNotMixed()
        {
            var c = new Canvas();
            // Two chains side by side: by position alone their objects would alternate.
            var a = Enumerable.Range(0, 3).Select(i => c.Node("Number", $"A{i}", OutlineKind.Parameter, x: i * 100)).ToList();
            var b = Enumerable.Range(0, 3).Select(i => c.Node("Number", $"B{i}", OutlineKind.Parameter, x: i * 100 + 50)).ToList();
            for (int i = 0; i < 2; i++)
            {
                c.Wire(a[i], null, a[i + 1], null);
                c.Wire(b[i], null, b[i + 1], null);
            }

            var lines = CanvasOutlineTests.Lines(CanvasOutline.Around(c.Build(), new[] { a[1], b[1] }, 1)["objects"]);
            Assert.Equal(new[] { "A0", "A1", "A2", "B0", "B1", "B2" }, lines.Select(l => l.Split('"')[1]));
        }

        [Fact]
        public void ALongList_IsCapped_NearestObjectsFirst()
        {
            var c = new Canvas();
            var hubs = Enumerable.Range(0, 20).Select(i => c.Node("Number", $"HUB{i}", OutlineKind.Parameter, x: 1000, y: i * 100)).ToList();
            foreach (var (hub, i) in hubs.Select((h, i) => (h, i)))
            {
                for (int k = 0; k < 10; k++)
                    c.Wire(c.Node("Number", $"IN{i}_{k}", OutlineKind.Parameter, x: 0, y: i * 100 + k), null, hub, null);
            }

            var o = CanvasOutline.Around(c.Build(), hubs, 1);
            var lines = CanvasOutlineTests.Lines(o["objects"]);
            Assert.Equal(CanvasOutline.MaxObjectLines, lines.Count);
            Assert.Equal(20, lines.Count(l => l.StartsWith("* "))); // every object asked for is shown
            Assert.Equal(220 - CanvasOutline.MaxObjectLines, (int)o["more"]);
            Assert.Contains("fewer objects", (string)o["note"]);
        }

        [Fact]
        public void OneObject_KeepsItsReply()
        {
            var c = new Canvas();
            var only = c.Node("Number", "ONLY", OutlineKind.Parameter);
            Assert.Equal(JTokenType.String, CanvasOutline.Around(c.Build(), only, 0)["around"].Type);
        }
    }
}
