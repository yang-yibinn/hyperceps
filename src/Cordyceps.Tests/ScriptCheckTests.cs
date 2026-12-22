using System;
using System.Collections.Generic;
using System.Linq;
using Cordyceps.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Cordyceps.Tests
{
    /// <summary>The host-free parts of gh_script(action='check'): what to read, the language line, the reply (Core/ScriptCheck).</summary>
    public class ScriptCheckTests
    {
        [Fact]
        public void Reads_TakeAName_OrAnObjectWithAccess()
        {
            var reads = ScriptCheck.ParseReads("{\"crvs\": \" ROOF CURVES \", \"cells\": {\"from\": \"cells.0\", \"access\": \"Tree\"}, \"r\": {\"from\": \"9ac1d04b\", \"access\": \"ids\"}}", out var error);
            Assert.Null(error);
            Assert.Equal(new[] { "crvs", "cells", "r" }, reads.Select(r => r.Name));
            Assert.Equal(new[] { "ROOF CURVES", "cells.0", "9ac1d04b" }, reads.Select(r => r.From));
            Assert.Equal(new[] { CheckAccess.List, CheckAccess.Tree, CheckAccess.Ids }, reads.Select(r => r.Access));
        }

        [Theory]
        [InlineData(null)]
        [InlineData(" ")]
        [InlineData("{}")]
        public void NoReads_AreFine_ForACheckOfTheModel(string json)
        {
            Assert.Empty(ScriptCheck.ParseReads(json, out var error));
            Assert.Null(error);
        }

        [Theory]
        [InlineData("[\"crvs\"]", "read must be a JSON object")]
        [InlineData("{crvs: 1", "read must be a JSON object")]
        [InlineData("{\"my crvs\": \"A\"}", "can't be a variable name")]
        [InlineData("{\"report\": \"A\"}", "give this output another name")]
        [InlineData("{\"a\": \"\"}", "read.a must name an output")]
        [InlineData("{\"a\": 5}", "read.a must name an output")]
        [InlineData("{\"a\": {\"from\": \"A\", \"access\": \"branches\"}}", "read.a.access must be list, tree, item or ids")]
        [InlineData("{\"a\": {\"from\": \"A\", \"access\": \"1\"}}", "read.a.access must be")]
        [InlineData("{\"a\": {\"form\": \"A\"}}", "not 'form'")]
        [InlineData("{\"a\": \"A\", \"a\": \"B\"}", "names 'a' twice")]
        public void ABadRead_SaysWhatIsWrong(string json, string expected)
        {
            Assert.Null(ScriptCheck.ParseReads(json, out var error));
            Assert.Contains(expected, error);
        }

        [Fact]
        public void AtMostTwentyReads()
        {
            string Json(int n) => "{" + string.Join(",", Enumerable.Range(0, n).Select(i => $"\"v{i}\": \"A\"")) + "}";
            Assert.Equal(20, ScriptCheck.ParseReads(Json(20), out _).Count);
            Assert.Null(ScriptCheck.ParseReads(Json(21), out var error));
            Assert.Contains("at most 20", error);
        }

        [Fact]
        public void WithoutALanguageLine_ItIsPython3_AndErrorLinesAreShifted()
        {
            Assert.Equal("#! python 3\nreport = 1", ScriptCheck.WithLanguage("report = 1", out int added));
            Assert.Equal(1, added);
            Assert.Equal("// #! csharp\nreport = 1;", ScriptCheck.WithLanguage("// #! csharp\nreport = 1;", out added));
            Assert.Equal(0, added);
        }

        [Theory]
        [InlineData("#! python 3\nreport = 1", "Python3")]
        [InlineData("#! python3\nreport = 1", "Python3")]
        [InlineData("#! python\nreport = 1", "Python3")]
        [InlineData("#! python 2\nreport = 1", "Python2")]
        [InlineData("// #! csharp\nreport = 1;", "CSharp")]
        [InlineData("report = 1", "Python3")]
        public void TheLanguageToLoad_ComesFromTheFirstLine(string text, string expected)
        {
            Assert.Equal(expected, ScriptCheck.EngineLanguage(text));
        }

        [Fact]
        public void Report_KeepsTextNumbersListsAndDictionaries()
        {
            string Json(object v) => ScriptCheck.Report(v, out var cut).ToString(Formatting.None) + (cut ? " CUT" : "");
            Assert.Equal("\"ok\"", Json("ok"));
            Assert.Equal("12", Json(12));
            Assert.Equal("true", Json(true));
            Assert.Equal("null", Json(null));
            Assert.Equal("\"NaN\"", Json(double.NaN));
            Assert.Equal("[\"a\",3.5,[1,2]]", Json(new List<object> { "a", 3.5, new[] { 1, 2 } }));
            Assert.Equal("{\"n\":2,\"ok\":true}", Json(new Dictionary<object, object> { ["n"] = 2, ["ok"] = true }));
            Assert.Equal("[\"00000000-0000-0000-0000-000000000000\"]", Json(new object[] { Guid.Empty }));
        }

        [Fact]
        public void ALongReport_IsCut_AndSaysSo()
        {
            var list = ScriptCheck.Report(Enumerable.Range(0, 100000).Select(i => (object)("item " + i)).ToList(), out bool cut);
            Assert.True(cut);
            Assert.InRange(list.ToString(Formatting.None).Length, 1000, ScriptCheck.MaxReportChars + 2000);

            var text = ScriptCheck.Report(new string('x', 50000), out cut);
            Assert.True(cut);
            Assert.Equal(ScriptCheck.MaxReportChars + 1, text.Value<string>().Length);

            ScriptCheck.Report(new string('x', 100), out cut);
            Assert.False(cut);
        }

        [Fact]
        public void AListThatContainsItself_Ends()
        {
            var loop = new List<object>();
            loop.Add(loop);
            Assert.NotNull(ScriptCheck.Report(loop, out _));
        }

        [Fact]
        public void Printed_IsTrimmedAndCut()
        {
            Assert.Null(ScriptCheck.Printed("\r\n"));
            Assert.Equal("a\nb", ScriptCheck.Printed("a\r\nb\r\n"));
            Assert.EndsWith("(10 more characters)", ScriptCheck.Printed(new string('x', ScriptCheck.MaxPrintedChars + 10)));
        }

        [Fact]
        public void Changes_AreNamed_AndReadingIsSilent()
        {
            Assert.Null(ScriptCheck.ChangeWarning(0, 0, 0, 0, 0, 0));
            // Rhino reports a move as an add, a delete and a replace.
            var moved = ScriptCheck.ChangeWarning(1, 1, 1, 0, 0, 0);
            Assert.Contains("1 Rhino object(s) moved or edited.", moved);
            Assert.DoesNotContain("added", moved);
            var many = ScriptCheck.ChangeWarning(3, 1, 0, 2, -1, 4);
            foreach (var part in new[] { "3 Rhino object(s) added", "1 Rhino object(s) deleted", "2 Rhino object(s) with changed properties", "1 canvas object(s) removed", "4 canvas output(s) recalculated", "Tell the user" })
                Assert.Contains(part, many);
        }
    }

    /// <summary>The engine call without Rhino: it reports that the engine is missing, and reads errors the way Rhino's engine gives them (Core/OffCanvasScript).</summary>
    public class OffCanvasScriptTests
    {
        [Fact]
        public void WithoutRhinosEngine_ItSaysSo_AndDoesNotThrow()
        {
            Assert.False(string.IsNullOrWhiteSpace(OffCanvasScript.Prepare("Python3")));
            var r = OffCanvasScript.Run("report = 1", new Dictionary<string, object>(), "report");
            Assert.True(r.Unavailable);
            Assert.False(string.IsNullOrWhiteSpace(r.Error));
        }

        public sealed class Pos { public int LineNumber { get; set; } }
        public sealed class Ref { public Pos Position { get; set; } }
        public sealed class Diagnostic { public string Severity { get; set; } public string Message { get; set; } public Ref Reference { get; set; } }
        public sealed class CompileError : Exception { public List<Diagnostic> Diagnosis { get; set; } }
        public sealed class RunError : Exception
        {
            public RunError(string message, Exception inner = null) : base(message, inner) { }
            public Pos Position { get; set; } = new Pos();
        }

        [Fact]
        public void ARuntimeError_KeepsItsMessageAndLine()
        {
            var r = new OffCanvasResult();
            OffCanvasScript.Explain(new RunError("list index out of range") { Position = new Pos { LineNumber = 3 } }, r);
            Assert.Equal("list index out of range", r.Error);
            Assert.Equal(3, r.Line);
        }

        [Fact]
        public void ACompileError_IsTakenFromTheFirstRealDiagnostic()
        {
            var inner = new CompileError
            {
                Diagnosis = new List<Diagnostic>
                {
                    new Diagnostic { Severity = "Warning", Message = "unused", Reference = new Ref { Position = new Pos { LineNumber = 1 } } },
                    new Diagnostic { Severity = "Error", Message = "invalid syntax ", Reference = new Ref { Position = new Pos { LineNumber = 2 } } }
                }
            };
            var r = new OffCanvasResult();
            OffCanvasScript.Explain(new RunError("Compile Error", inner), r);
            Assert.Equal("invalid syntax", r.Error);
            Assert.Equal(2, r.Line);
        }

        [Fact]
        public void AnErrorWithoutAPosition_HasNoLine()
        {
            var r = new OffCanvasResult();
            OffCanvasScript.Explain(new InvalidOperationException("no"), r);
            Assert.Equal("no", r.Error);
            Assert.Equal(0, r.Line);
        }
    }
}
