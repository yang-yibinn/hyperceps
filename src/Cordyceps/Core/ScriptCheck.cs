using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace Cordyceps.Core
{
    /// <summary>How a check gets an output's data: every item in one list, the data tree, the first item, or the ids of the Rhino objects it references.</summary>
    internal enum CheckAccess { List, Tree, Item, Ids }

    /// <summary>One variable of a check: its name in the script, the output it reads ('obj' or 'obj.port') and how.</summary>
    internal sealed class CheckRead
    {
        public string Name { get; set; }
        public string From { get; set; }
        public CheckAccess Access { get; set; }
    }

    /// <summary>
    /// The host-free parts of gh_script(action='check'): what to read, the script's language, and the reply.
    /// A check runs a short script on data already on the canvas without putting anything on it. In one
    /// long real session almost half of an agent's calls built, fed, read and deleted temporary checker
    /// components, and one of them came back on the user's canvas.
    /// </summary>
    internal static class ScriptCheck
    {
        public const string ReportName = "report";
        public const int MaxReads = 20;
        public const int MaxItems = 20000;      // per check, over everything it reads
        public const int MaxReportChars = 8000;
        public const int MaxPrintedChars = 4000;
        private const int MaxDepth = 5;
        private const string Python = "#! python 3";

        private static readonly Regex Identifier = new Regex(@"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant);

        /// <summary>Reads <c>{"crvs": "ROOF CURVES", "cells": {"from": "cells.0", "access": "tree"}}</c>. Nothing is valid: a check may look at the Rhino model only.</summary>
        public static List<CheckRead> ParseReads(string json, out string error)
        {
            error = null;
            var reads = new List<CheckRead>();
            if (string.IsNullOrWhiteSpace(json)) return reads;

            const string shape = "read must be a JSON object of variable names and outputs, e.g. {\"crvs\": \"ROOF CURVES\", \"cells\": {\"from\": \"cells.0\", \"access\": \"tree\"}}";
            try
            {
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind != JsonValueKind.Object) { error = shape; return null; }
                foreach (var p in doc.RootElement.EnumerateObject())
                {
                    var read = ParseRead(p, out error);
                    if (error == null && reads.Any(r => r.Name == p.Name)) error = $"read names '{p.Name}' twice";
                    if (error != null) return null;
                    reads.Add(read);
                }
            }
            catch (JsonException) { error = shape; return null; }

            if (reads.Count <= MaxReads) return reads;
            error = $"read takes at most {MaxReads} outputs per check";
            return null;
        }

        private static CheckRead ParseRead(JsonProperty p, out string error)
        {
            error = null;
            if (!Identifier.IsMatch(p.Name)) { error = $"read: '{p.Name}' can't be a variable name; use letters, digits and _"; return null; }
            if (p.Name == ReportName) { error = $"read: '{ReportName}' is the script's result; give this output another name"; return null; }

            var read = new CheckRead { Name = p.Name };
            if (p.Value.ValueKind == JsonValueKind.String)
                read.From = p.Value.GetString();
            else if (p.Value.ValueKind == JsonValueKind.Object)
            {
                foreach (var f in p.Value.EnumerateObject())
                {
                    var text = f.Value.ValueKind == JsonValueKind.String ? f.Value.GetString() : null;
                    if (f.Name == "from") read.From = text;
                    else if (f.Name == "access" && Enum.GetNames(typeof(CheckAccess)).Any(n => string.Equals(n, text, StringComparison.OrdinalIgnoreCase)))
                        read.Access = (CheckAccess)Enum.Parse(typeof(CheckAccess), text, true);
                    else
                    {
                        error = f.Name == "access"
                            ? $"read.{p.Name}.access must be list, tree, item or ids"
                            : $"read.{p.Name} takes 'from' and 'access', not '{f.Name}'";
                        return null;
                    }
                }
            }
            if (string.IsNullOrWhiteSpace(read.From)) { error = $"read.{p.Name} must name an output, e.g. \"ROOF CURVES\" or \"cells.0\""; return null; }
            read.From = read.From.Trim();
            return read;
        }

        /// <summary>
        /// The text to run. Without a language line it is Python 3, and that line is added above it:
        /// <paramref name="addedLines"/> is what to take off the line numbers in errors.
        /// </summary>
        public static string WithLanguage(string code, out int addedLines)
        {
            addedLines = ScriptDirective.HasDirective(code) ? 0 : 1;
            return addedLines == 0 ? code : Python + "\n" + code;
        }

        /// <summary>Rhino's name for the language of <paramref name="text"/>, read from its first line: Python3, Python2 or CSharp.</summary>
        public static string EngineLanguage(string text)
        {
            var line = (ScriptDirective.ExtractDirective(text) ?? Python).ToLowerInvariant();
            if (line.Contains("csharp") || line.Contains("c#")) return "CSharp";
            return Regex.IsMatch(line, @"python\s*2") ? "Python2" : "Python3";
        }

        /// <summary>The script's report as JSON, at most <see cref="MaxReportChars"/> long: text and numbers as they are, lists and dictionaries kept, anything else as its text.</summary>
        public static JToken Report(object value, out bool cut)
        {
            int budget = MaxReportChars;
            cut = false;
            return Token(value, 0, ref budget, ref cut);
        }

        private static JToken Token(object value, int depth, ref int budget, ref bool cut)
        {
            switch (value)
            {
                case null: budget -= 4; return JValue.CreateNull();
                case string s: return Text(s, ref budget, ref cut);
                case bool b: budget -= 5; return new JValue(b);
                case double d: budget -= 12; return double.IsNaN(d) || double.IsInfinity(d) ? new JValue(d.ToString(CultureInfo.InvariantCulture)) : new JValue(d);
                case float f: budget -= 12; return new JValue(f);
                case int or long or short or byte or uint: budget -= 6; return new JValue(Convert.ToInt64(value));
            }
            if (depth < MaxDepth && value is IDictionary map)
            {
                var o = new JObject();
                foreach (DictionaryEntry e in map)
                {
                    if (budget <= 0) { cut = true; break; }
                    var key = Convert.ToString(e.Key, CultureInfo.InvariantCulture) ?? "";
                    budget -= key.Length + 4;
                    o[key] = Token(e.Value, depth + 1, ref budget, ref cut);
                }
                return o;
            }
            if (depth < MaxDepth && value is IEnumerable items && !(value is IFormattable))
            {
                var a = new JArray();
                foreach (var x in items)
                {
                    if (budget <= 0) { cut = true; break; }
                    budget -= 2;
                    a.Add(Token(x, depth + 1, ref budget, ref cut));
                }
                return a;
            }
            return Text(value is IFormattable f2 ? f2.ToString(null, CultureInfo.InvariantCulture) : value.ToString(), ref budget, ref cut);
        }

        private static JToken Text(string s, ref int budget, ref bool cut)
        {
            s ??= "";
            if (s.Length > budget)
            {
                cut = true;
                s = s.Substring(0, Math.Max(0, budget)) + "…";
            }
            budget -= s.Length + 2;
            return new JValue(s);
        }

        /// <summary>What the script printed, cut at <see cref="MaxPrintedChars"/>; null when it printed nothing.</summary>
        public static string Printed(string text)
        {
            var s = (text ?? "").Replace("\r\n", "\n").TrimEnd();
            if (s.Length == 0) return null;
            return s.Length <= MaxPrintedChars ? s : s.Substring(0, MaxPrintedChars) + $"… ({s.Length - MaxPrintedChars} more characters)";
        }

        /// <summary>How much an output held: "12", "12 in 3 branches".</summary>
        public static string Amount(int items, int branches) => branches > 1 ? $"{items} in {branches} branches" : items.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// The warning when a check changed something, or null. <paramref name="added"/> and
        /// <paramref name="deleted"/> are Rhino's own events, where moving or editing an object counts as
        /// one of each besides <paramref name="replaced"/>.
        /// </summary>
        public static string ChangeWarning(int added, int deleted, int replaced, int attributes, int canvasObjects, int recalculated)
        {
            var parts = new List<string>();
            if (added - replaced > 0) parts.Add($"{added - replaced} Rhino object(s) added");
            if (deleted - replaced > 0) parts.Add($"{deleted - replaced} Rhino object(s) deleted");
            if (replaced > 0) parts.Add($"{replaced} Rhino object(s) moved or edited");
            if (attributes > 0) parts.Add($"{attributes} Rhino object(s) with changed properties");
            if (canvasObjects != 0) parts.Add($"{Math.Abs(canvasObjects)} canvas object(s) {(canvasObjects > 0 ? "added" : "removed")}");
            if (recalculated > 0) parts.Add($"{recalculated} canvas output(s) recalculated");
            return parts.Count == 0 ? null
                : "This check changed something: " + string.Join(", ", parts) + ". A check should only read. Tell the user what changed, and make changes with gh_batch or rhino_scene.";
        }
    }
}
