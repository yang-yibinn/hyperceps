using System.Linq;
using Cordyceps.Core;
using Xunit;

namespace Cordyceps.Tests
{
    /// <summary>One name or a JSON list of names in 'id' (Core/IdList), for outline, outputs and settings.</summary>
    public class IdListTests
    {
        [Fact]
        public void OneName_StaysAName_EvenWhenItStartsWithABracket()
        {
            Assert.False(IdList.IsList("LOFT"));
            Assert.False(IdList.IsList("[A] CURVES"));
            Assert.False(IdList.IsList(null));
            Assert.Equal(new[] { "LOFT" }, IdList.Parse(" LOFT ", "outline", out var error));
            Assert.Null(error);
        }

        [Fact]
        public void AList_IsReadInOrder()
        {
            const string text = " [\"UPPER\", \" 9ac1d04b \", \"[A] CURVES\"] ";
            Assert.True(IdList.IsList(text));
            Assert.Equal(new[] { "UPPER", "9ac1d04b", "[A] CURVES" }, IdList.Parse(text, "outline", out var error));
            Assert.Null(error);
        }

        [Theory]
        [InlineData("[743e31f1, 771e4825]", "outputs expects a JSON list of strings")]
        [InlineData("[]", "outputs needs at least one object")]
        [InlineData("[\"A\", 5]", "id[1] must be a non-empty object name")]
        [InlineData(null, "outputs needs 'id'")]
        public void ABadList_SaysWhatIsWrong_InTheActionsName(string text, string expected)
        {
            Assert.Null(IdList.Parse(text, "outputs", out var error));
            Assert.StartsWith(expected, error);
        }

        [Fact]
        public void AtMostFifty()
        {
            string List(int n) => "[" + string.Join(",", Enumerable.Repeat("\"A\"", n)) + "]";
            Assert.Equal(IdList.MaxItems, IdList.Parse(List(IdList.MaxItems), "outline", out _).Count);
            Assert.Null(IdList.Parse(List(IdList.MaxItems + 1), "outline", out var error));
            Assert.Contains("at most 50", error);
        }
    }
}
