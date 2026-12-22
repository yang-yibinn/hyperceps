using System;
using System.Collections.Generic;
using System.Linq;
using Cordyceps.Core;
using Cordyceps.Tools.Batch;
using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Rhino;
using Rhino.DocObjects;

namespace Cordyceps.Tools.Unified
{
    /// <summary>
    /// gh_script(action='check'): run a short script on outputs of the canvas, or on the Rhino model,
    /// without placing a component. It belongs to gh_script, not gh_inspect, so that a client's approval
    /// for running scripts covers it. It can't be made read-only (a script has the user's rights), so the
    /// script gets copies of the canvas's data, and the reply warns when objects changed.
    /// </summary>
    public partial class GhScriptTool
    {
        private string ActionCheck(string code, string read)
        {
            var reads = ScriptCheck.ParseReads(read, out var readError);
            if (reads == null) return ToolHelpers.ErrorResponse(readError);

            var liveness = SolverState.Shared.Derive();
            if (liveness.Ui == UiLiveness.Blocked)
                return StatusEnvelope.BusyResult(liveness);

            return _context.ExecuteOnUiThread(() =>
            {
                if (!ToolHelpers.TryGetActiveDocument(_context, out var doc, out var docError))
                    return ToolHelpers.ErrorResponse(docError);

                // Before anything is read or watched: Rhino may solve while it loads a language.
                var text = ScriptCheck.WithLanguage(code, out int addedLines);
                var notReady = OffCanvasScript.Prepare(ScriptCheck.EngineLanguage(text));

                var errors = new List<string>();
                var notes = new List<string>();
                var inputs = new Dictionary<string, object>();
                var amounts = new JObject();
                var canvas = new BatchCanvas(doc);
                int total = 0;
                foreach (var r in reads)
                {
                    var output = ResolveCheckOutput(canvas, r, errors);
                    if (output == null) continue;
                    total += output.VolatileDataCount;
                    if (total > ScriptCheck.MaxItems)
                    {
                        errors.Add($"read: more than {ScriptCheck.MaxItems} items in all; read fewer outputs, or a smaller one");
                        break;
                    }
                    if (output.Attributes?.GetTopLevel?.DocObject is IGH_ActiveObject owner && owner.Phase != GH_SolutionPhase.Computed)
                        notes.Add($"'{r.From}' hasn't solved since its last change, so its data is old or missing");
                    inputs[r.Name] = CheckData(output, r.Access);
                    amounts[r.Name] = ScriptCheck.Amount(output.VolatileDataCount, output.VolatileData.PathCount);
                }
                if (errors.Count > 0)
                    return ToolHelpers.ErrorResponse("The check didn't run. " + string.Join("; ", errors));

                OffCanvasResult result;
                string changed;
                using (var watch = new ChangeWatch(doc))
                {
                    result = OffCanvasScript.Run(text, inputs, ScriptCheck.ReportName, notReady);
                    changed = watch.Warning();
                }

                var reply = new JObject { ["success"] = result.Error == null };
                if (result.Unavailable)
                    reply["error"] = $"Rhino's script engine can't run a check here ({result.Error}). Use a temporary script component instead: see gh_inspect(action='skill', topic='scripts')";
                else if (result.Error != null)
                {
                    reply["error"] = result.Error;
                    if (result.Line > addedLines) reply["line"] = result.Line - addedLines;
                }
                else
                {
                    reply["report"] = ScriptCheck.Report(result.Report, out bool cut);
                    if (cut) notes.Add($"the report was cut at about {ScriptCheck.MaxReportChars} characters; report counts or the exceptions only");
                    if (result.Report == null) notes.Add("the script didn't set 'report'");
                }
                var printed = ScriptCheck.Printed(result.Printed);
                if (printed != null) reply["printed"] = printed;
                if (amounts.Count > 0) reply["read"] = amounts;
                if (changed != null) reply["warning"] = changed;
                if (notes.Count > 0) reply["notes"] = new JArray(notes);
                reply["ms"] = result.Ms;
                return reply.ToString(Formatting.None);
            });
        }

        /// <summary>The one output a read names. A component with several needs the port, and the error lists them.</summary>
        private static IGH_Param ResolveCheckOutput(BatchCanvas canvas, CheckRead r, List<string> errors)
        {
            var path = "read." + r.Name;
            var (item, port) = canvas.ResolveObjectOrPort(r.From, path, errors);
            if (item == null) return null;
            if (port != null) return canvas.ResolvePort(item, port, false, path, errors);
            if (item.Outputs.Count == 1) return item.Outputs[0];
            errors.Add(item.Outputs.Count == 0
                ? $"{path}: {item.Label} has no outputs"
                : $"{path}: {item.Label} has several outputs; name one, e.g. '{r.From}.0'. Outputs: "
                  + string.Join(", ", item.Outputs.Select((p, i) => $"{i} {p.NickName} ({p.Name})")));
            return null;
        }

        /// <summary>Copies of an output's data, so a script that edits its input doesn't edit the canvas.</summary>
        private static object CheckData(IGH_Param output, CheckAccess access)
        {
            var data = output.VolatileData;
            switch (access)
            {
                case CheckAccess.Item:
                    return data.AllData(true).Take(1).Select(Copy).FirstOrDefault();
                case CheckAccess.Ids:
                    return data.AllData(false).Select(g => g is IGH_GeometricGoo geo && geo.IsReferencedGeometry ? (object)geo.ReferenceID.ToString() : null).ToList();
                case CheckAccess.Tree:
                    var tree = new DataTree<object>();
                    for (int b = 0; b < data.PathCount; b++)
                    {
                        tree.EnsurePath(data.get_Path(b));
                        foreach (var x in data.get_Branch(b))
                            tree.Add(Copy(x as IGH_Goo), data.get_Path(b));
                    }
                    return tree;
                default:
                    return data.AllData(false).Select(Copy).ToList();
            }
        }

        private static object Copy(IGH_Goo goo) => goo == null ? null : (goo.Duplicate() ?? goo).ScriptVariable();

        /// <summary>
        /// What changes while a check runs. Rhino's own events count added, deleted, moved and edited
        /// objects. For the canvas, an output that was recalculated holds new data objects, so its first
        /// item is compared before and after. Grasshopper's solve event won't do: every tool call has it
        /// solve once more to refresh Hyperceps's own component, and that can happen in the middle of a check.
        /// </summary>
        private sealed class ChangeWatch : IDisposable
        {
            private readonly GH_Document _doc;
            private readonly int _objects;
            private readonly List<(IGH_Param Output, object First)> _outputs = new List<(IGH_Param, object)>();
            private int _added, _deleted, _replaced, _attributes;

            public ChangeWatch(GH_Document doc)
            {
                _doc = doc;
                _objects = doc.ObjectCount;
                var own = ToolHelpers.GetCordycepsInfrastructureIds(doc);
                foreach (var obj in doc.Objects.Where(o => !own.Contains(o.InstanceGuid)))
                {
                    foreach (var output in BatchItem.LiveOutputs(obj))
                        _outputs.Add((output, First(output)));
                }
                RhinoDoc.AddRhinoObject += OnAdd;
                RhinoDoc.DeleteRhinoObject += OnDelete;
                RhinoDoc.ReplaceRhinoObject += OnReplace;
                RhinoDoc.ModifyObjectAttributes += OnAttributes;
            }

            public string Warning() => ScriptCheck.ChangeWarning(_added, _deleted, _replaced, _attributes, _doc.ObjectCount - _objects,
                _outputs.Count(o => !ReferenceEquals(o.First, First(o.Output))));

            private static object First(IGH_Param output) => output.VolatileData.AllData(true).FirstOrDefault();

            private void OnAdd(object s, RhinoObjectEventArgs e) => _added++;
            private void OnDelete(object s, RhinoObjectEventArgs e) => _deleted++;
            private void OnReplace(object s, RhinoReplaceObjectEventArgs e) => _replaced++;
            private void OnAttributes(object s, RhinoModifyObjectAttributesEventArgs e) => _attributes++;

            public void Dispose()
            {
                RhinoDoc.AddRhinoObject -= OnAdd;
                RhinoDoc.DeleteRhinoObject -= OnDelete;
                RhinoDoc.ReplaceRhinoObject -= OnReplace;
                RhinoDoc.ModifyObjectAttributes -= OnAttributes;
            }
        }
    }
}
