using System;
using System.Linq;
using Cordyceps.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Cordyceps.Tests
{
    public class ComponentSettingsTests
    {
        private static readonly Guid Expression = new("9df5e896-552d-4c8c-b9ca-4fc147ffa022");
        private static readonly Guid PointOnCurve = new("7f6a9d34-0470-4bb7-aadd-07496bcbe572");

        [Fact]
        public void SingleAndMultipleTargetsKeepDotsOrderAndCase()
        {
            var single = ComponentSettings.ParseTargets("  A.B  ", out var error);
            Assert.Null(error);
            Assert.Equal("A.B", Assert.Single(single));
            string[] names = { "f", "A.B", "0fedcba9", "Name, with comma", Guid.NewGuid().ToString() };
            var many = ComponentSettings.ParseTargets(JsonConvert.SerializeObject(names), out error);
            Assert.Null(error);
            Assert.Equal(names, many);
        }

        [Theory]
        [InlineData(null)]
        [InlineData(" ")]
        [InlineData("[]")]
        [InlineData("[\"a\", \" \"]")]
        [InlineData("[\"a\", false]")]
        [InlineData("[null]")]
        [InlineData("[{}]")]
        [InlineData("[[\"a\"]]")]
        [InlineData("[\"a\"")]
        [InlineData("[\"a\"] trailing")]
        public void InvalidInputNeverStartsALookup(string id)
        {
            Assert.Null(ComponentSettings.ParseTargets(id, out var error));
            Assert.False(string.IsNullOrWhiteSpace(error));
        }

        [Fact]
        public void LimitsTargetsLikeTree()
        {
            string List(int n) => JsonConvert.SerializeObject(Enumerable.Repeat("expr", n));
            Assert.Equal(50, ComponentSettings.ParseTargets(List(50), out _).Count);
            Assert.Null(ComponentSettings.ParseTargets(List(51), out var error));
            Assert.Contains("50", error);
        }

        [Theory]
        [InlineData("if(x<0,0,x)")]
        [InlineData("  if(t>limit,limit,t)  ")]
        [InlineData("\"a\" & \"b\"")]
        [InlineData("")]
        public void FormulaIsExactText(string text)
        {
            var result = ComponentSettings.Read(Expression, new { Expression = text, Parameter = 0.1 }, out var error);
            Assert.Null(error);
            Assert.Single(result);
            Assert.Equal(text, result.Value<string>("expression"));
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(0.375)]
        [InlineData(1.0)]
        public void PointParameterIsANumber(double value)
        {
            var result = ComponentSettings.Read(PointOnCurve, new { Parameter = value }, out var error);
            Assert.Null(error);
            Assert.Single(result);
            Assert.Equal(JTokenType.Float, result["parameter"].Type);
            Assert.Equal(value, result.Value<double>("parameter"));
        }

        private class Unreadable
        {
            public bool Accessed { get; private set; }
            public string Expression
            {
                get { Accessed = true; throw new InvalidOperationException("private detail"); }
            }
        }

        [Fact]
        public void UnsupportedTypeNeverInvokesALookalikeGetter()
        {
            var other = new Unreadable();
            Assert.Null(ComponentSettings.Read(Guid.Empty, other, out var error));
            Assert.Contains("only Expression and Point On Curve", error);
            Assert.False(other.Accessed);
        }

        [Fact]
        public void UnavailableValuesAreReportedWithoutInventingDefaultsOrLeakingExceptions()
        {
            Assert.Null(ComponentSettings.Read(Expression, new Unreadable(), out var error));
            Assert.DoesNotContain("private detail", error);
            Assert.Null(ComponentSettings.Read(Expression, new { Expression = (string)null }, out _));
            Assert.Null(ComponentSettings.Read(PointOnCurve, new object(), out _));
            Assert.Null(ComponentSettings.Read(PointOnCurve, new { Parameter = "0.5" }, out _));
            Assert.Null(ComponentSettings.Read(PointOnCurve, new { Parameter = double.NaN }, out _));
        }
    }
}
