using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace Cordyceps.Core
{
    /// <summary>What a script run off the canvas gave: its report, what it printed, or its error with the line.</summary>
    internal sealed class OffCanvasResult
    {
        public object Report { get; set; }
        public string Printed { get; set; }
        public string Error { get; set; }
        /// <summary>The line of the error in the text that ran, or 0 when unknown.</summary>
        public int Line { get; set; }
        /// <summary>True when Rhino's script engine itself couldn't be used, so the script never ran.</summary>
        public bool Unavailable { get; set; }
        public long Ms { get; set; }
    }

    /// <summary>
    /// Runs a Python 3 or C# script with Rhino 8's own script engine, without a script component.
    /// McNeel calls this API (Rhino.Runtime.Code) undocumented and still maturing, so it is reached by
    /// reflection: if a Rhino update changes it, a check says so instead of the plugin failing to load.
    /// Tested with Rhino 8.30. Call on the UI thread.
    ///
    /// Rhino loads a script language only when something first needs it. Until then the engine answers
    /// "Can not determine language", so call <see cref="Prepare"/> first: it does what a script component
    /// does when it is placed. The first start of a session takes a few seconds, later ones nothing.
    /// </summary>
    internal static class OffCanvasScript
    {
        private const string EngineName = "Rhino.Runtime.Code";
        private const string PlatformName = "RhinoCodePlatform.Rhino3D";

        /// <summary>
        /// Loads the language if this Rhino session hasn't yet, and waits until it is ready. Returns why it
        /// couldn't, or null. A failure isn't final: pass it to <see cref="Run"/>, which still tries.
        /// Rhino handles other work while it loads, a scheduled solve included, so do this before reading
        /// the canvas's data and before watching for changes.
        /// </summary>
        /// <param name="language">The language's name in Rhino's LanguageSpec: Python3, Python2 or CSharp (<see cref="ScriptCheck.EngineLanguage"/>).</param>
        public static string Prepare(string language)
        {
            try
            {
                var specType = Need(Find(EngineName).GetType(EngineName + ".Languages.LanguageSpec"), "LanguageSpec");
                var spec = Need(specType.GetProperty(language, BindingFlags.Public | BindingFlags.Static), language).GetValue(null);
                // The last argument leaves Rhino's script server off, which a check doesn't need.
                Need(Find(PlatformName).GetType(PlatformName + ".Registrar")?.GetMethod("StartScriptingLanguages", new[] { specType, typeof(bool) }), "StartScriptingLanguages")
                    .Invoke(null, new[] { spec, (object)false });
                return null;
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException))
            {
                return (ex as TargetInvocationException)?.InnerException?.Message ?? ex.Message;
            }
        }

        /// <param name="notReady">What <see cref="Prepare"/> returned, for the error when the language is missing.</param>
        public static OffCanvasResult Run(string code, IReadOnlyDictionary<string, object> inputs, string reportName, string notReady = null)
        {
            var clock = Stopwatch.StartNew();
            var result = new OffCanvasResult();
            using var printed = new MemoryStream();
            object outputs = null;
            try
            {
                var engine = Find(EngineName);
                var contextType = Need(engine.GetType(EngineName + ".Execution.RunContext"), "RunContext");
                var run = Need(engine.GetType(EngineName + ".RhinoCode")?.GetMethod("RunScript", new[] { typeof(string), contextType }), "RunScript");

                var context = Need(contextType.GetConstructor(new[] { typeof(string), typeof(bool), typeof(bool) }), "RunContext constructor")
                    .Invoke(new object[] { "Hyperceps check", false, false });
                using var disposable = context as IDisposable;
                Need(contextType.GetProperty("AutoApplyParams"), "AutoApplyParams").SetValue(context, true);
                Need(contextType.GetProperty("OutputStream"), "OutputStream").SetValue(context, printed);

                var ins = Need(contextType.GetProperty("Inputs"), "Inputs").GetValue(context);
                outputs = Need(contextType.GetProperty("Outputs"), "Outputs").GetValue(context);
                var item = Need(ins.GetType().GetProperty("Item", new[] { typeof(string) }), "Inputs[name]");
                foreach (var kv in inputs)
                    item.SetValue(ins, kv.Value, new object[] { kv.Key });
                item.SetValue(outputs, null, new object[] { reportName });

                try { run.Invoke(null, new[] { code, context }); }
                catch (TargetInvocationException t) when (t.InnerException != null)
                {
                    Explain(t.InnerException, result);
                    if (t.InnerException.GetType().Name == "CodeLanguageNotFoundException")
                    {
                        result.Unavailable = true;
                        result.Error = "the script's language isn't loaded" + (notReady == null ? "" : ": " + notReady);
                    }
                }

                if (result.Error == null)
                    result.Report = Read(outputs, reportName);
                result.Printed = Encoding.UTF8.GetString(printed.ToArray());
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException))
            {
                result.Unavailable = true;
                result.Error = (ex as TargetInvocationException)?.InnerException?.Message ?? ex.Message;
            }
            result.Ms = clock.ElapsedMilliseconds;
            return result;
        }

        private static Assembly Find(string name) =>
            AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name) ?? Assembly.Load(name);

        private static T Need<T>(T member, string name) where T : class =>
            member ?? throw new MissingMemberException($"this Rhino version's script engine has no {name}");

        private static object Read(object outputs, string name)
        {
            var tryGet = Need(outputs.GetType().GetMethods().FirstOrDefault(m => m.Name == "TryGet" && !m.IsGenericMethod
                && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == typeof(string)), "Outputs.TryGet");
            var args = new object[] { name, null };
            return (bool)tryGet.Invoke(outputs, args) ? args[1] : null;
        }

        /// <summary>The first real error and its line: from the compiler's diagnosis when there is one, else from the exception.</summary>
        internal static void Explain(Exception ex, OffCanvasResult result)
        {
            result.Error = ex.Message;
            result.Line = Line(Get(ex, "Position"));
            for (var e = ex; e != null; e = e.InnerException)
            {
                if (!(Get(e, "Diagnosis") is IEnumerable diagnosis)) continue;
                var first = diagnosis.Cast<object>().FirstOrDefault(d => Convert.ToString(Get(d, "Severity")) == "Error");
                if (first == null) continue;
                result.Error = Convert.ToString(Get(first, "Message"))?.Trim();
                result.Line = Line(Get(Get(first, "Reference"), "Position"));
                return;
            }
        }

        private static int Line(object position) => Get(position, "LineNumber") is int line && line > 0 ? line : 0;

        private static object Get(object target, string property)
        {
            try { return target?.GetType().GetProperty(property)?.GetValue(target); }
            catch (Exception ex) when (ex is TargetInvocationException || ex is AmbiguousMatchException) { return null; }
        }
    }
}
