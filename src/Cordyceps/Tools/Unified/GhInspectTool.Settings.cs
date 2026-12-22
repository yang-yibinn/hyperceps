using System.Collections.Generic;
using Cordyceps.Core;
using Cordyceps.Tools.Batch;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Cordyceps.Tools.Unified
{
    public partial class GhInspectTool
    {
        private string ActionSettings(string id)
        {
            var targets = ComponentSettings.ParseTargets(id, out var error);
            if (targets == null) return ToolHelpers.ErrorResponse(error);

            var liveness = SolverState.Shared.Derive();
            if (liveness.Ui == UiLiveness.Blocked)
                return StatusEnvelope.BusyResult(liveness);

            return _context.ExecuteOnUiThread(() =>
            {
                if (!ToolHelpers.TryGetActiveDocument(_context, out var doc, out var docError))
                    return ToolHelpers.ErrorResponse(docError);

                // Use the same protected-object filtering and name resolution as tree.
                // A setting belongs to the whole object, even if its name contains a dot.
                var canvas = new BatchCanvas(doc);
                var errors = new List<string>();
                var settings = new JArray();
                for (int i = 0; i < targets.Count; i++)
                {
                    string path = targets.Count == 1 ? "id" : $"id[{i}]";
                    var item = canvas.Resolve(targets[i], path, errors);
                    if (item == null) continue;

                    var obj = item.Obj;
                    var entry = ComponentSettings.Read(obj.ComponentGuid, obj, out var reason);
                    if (entry == null)
                    {
                        errors.Add($"{path}: {item.Label} — {reason}");
                        continue;
                    }
                    entry["target"] = targets[i];
                    entry["id"] = canvas.Prefix(obj.InstanceGuid);
                    entry["name"] = obj.Name;
                    settings.Add(entry);
                }

                var result = new JObject { ["success"] = errors.Count == 0, ["settings"] = settings };
                if (errors.Count > 0) result["errors"] = new JArray(errors);
                return result.ToString(Formatting.None);
            });
        }
    }
}
