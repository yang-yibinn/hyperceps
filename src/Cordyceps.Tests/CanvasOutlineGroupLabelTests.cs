using System;
using System.Collections.Generic;
using Cordyceps.Core.Batch;
using Cordyceps.Core.Outline;
using Newtonsoft.Json.Linq;
using Xunit;
using Canvas = Cordyceps.Tests.CanvasOutlineTests.Canvas;

namespace Cordyceps.Tests
{
    public class CanvasOutlineGroupLabelTests
    {
        private static JObject Open(OutlineModel model, params string[] names)
        {
            var errors = new List<string>();
            var result = CanvasOutline.Open(model, names, errors);
            Assert.Empty(errors);
            return result;
        }

        [Theory]
        [InlineData(null, false)]
        [InlineData("", false)]
        [InlineData("  ", true)]
        public void OverviewLabelOpensTheSameDetailAsTheBareId(string name, bool thallus)
        {
            var c = new Canvas();
            var group = c.Group(name, 0, c.Node("Panel", "NOTE"));
            group.IsThallus = thallus;
            var model = c.Build();
            var line = Assert.Single(CanvasOutlineTests.Lines(CanvasOutline.Overview(model)["groups"]));
            var label = line.Split(" · ")[0];

            Assert.Equal((thallus ? "THALLUS " : "") + $"(unnamed group {group.ShortId})", label);
            Assert.True(JToken.DeepEquals(Open(model, group.ShortId), Open(model, label)));
        }

        [Fact]
        public void LabelListKeepsRequestOrderAndOpensEachGroupOnce()
        {
            var c = new Canvas();
            var a = c.Group("", 0, c.Node("Panel"));
            var b = c.Group("", 1, c.Node("Panel"));
            var named = c.Group("INPUTS", 2, c.Node("Panel"));
            var result = Open(c.Build(), b.Title, named.Name, a.Title, b.ShortId);

            Assert.Equal(new[] { b.ShortId, named.ShortId, a.ShortId }, result["groups"].Values<string>("id"));
        }

        [Fact]
        public void SharedPrefixRequiresTheFullDisplayedLabel()
        {
            var c = new Canvas();
            var a = c.Group("", 0, c.Node("Panel"));
            var b = c.Group("", 1, c.Node("Panel"));
            var first = Guid.Parse("12ab34cd-1000-4000-8000-000000000000");
            var second = Guid.Parse("12ab34cd-2000-4000-8000-000000000000");
            var prefixes = new GuidPrefixIndex(new[] { first, second });
            a.Id = first.ToString();
            b.Id = second.ToString();
            a.ShortId = prefixes.Shortest(first);
            b.ShortId = prefixes.Shortest(second);
            var model = c.Build();

            Assert.Equal(b.ShortId, (string)Open(model, b.Title)["groups"][0]["id"]);
            var errors = new List<string>();
            Assert.Null(CanvasOutline.Open(model, new[] { "(unnamed group 12ab34cd)" }, errors));
            Assert.Contains("no group named", Assert.Single(errors));
        }

        [Theory]
        [InlineData("")]
        [InlineData(" suffix")]
        public void ExistingNameAndPrefixMatchesKeepPriority(string suffix)
        {
            var c = new Canvas();
            var unnamed = c.Group("", 0, c.Node("Panel"));
            var named = c.Group(unnamed.Title + suffix, 1, c.Node("Panel"));
            var model = c.Build();

            Assert.Equal(named.ShortId, (string)Open(model, unnamed.Title)["groups"][0]["id"]);
            Assert.Equal(unnamed.ShortId, (string)Open(model, unnamed.ShortId)["groups"][0]["id"]);
        }

        [Fact]
        public void StaleLabelCannotOpenARenamedGroup()
        {
            var c = new Canvas();
            var group = c.Group("", 0, c.Node("Panel"));
            var oldLabel = group.Title;
            group.Name = "RENAMED";
            var errors = new List<string>();

            Assert.Null(CanvasOutline.Open(c.Build(), new[] { oldLabel }, errors));
            Assert.Contains("no group named", Assert.Single(errors));
        }
    }
}
