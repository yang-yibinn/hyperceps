using System.Collections.Generic;
using System.Linq;
using Cordyceps.Core;
using Cordyceps.Tools.Batch;
using Grasshopper.Kernel;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Cordyceps.Tools.Unified
{
    /// <summary>gh_inspect(action='outputs', id='[...]'): the output values of several objects in one call.</summary>
    public partial class GhInspectTool
    {
        private string ActionOutputsList(string id)
        {
            var targets = IdList.Parse(id, "outputs", out var error);
            if (targets == null) return ToolHelpers.ErrorResponse(error);

            var liveness = SolverState.Shared.Derive();
            if (liveness.Ui == UiLiveness.Blocked)
                return StatusEnvelope.BusyResult(liveness);

            return _context.ExecuteOnUiThread(() =>
            {
                if (!ToolHelpers.TryGetActiveDocument(_context, out var doc, out var docError))
                    return ToolHelpers.ErrorResponse(docError);

                // The same protected-object filtering and name resolution as tree and settings.
                var canvas = new BatchCanvas(doc);
                var errors = new List<string>();
                var objects = new JArray();
                for (int i = 0; i < targets.Count; i++)
                {
                    var item = canvas.Resolve(targets[i], $"id[{i}]", errors);
                    if (item == null) continue;
                    objects.Add(new JObject
                    {
                        ["id"] = targets[i],
                        ["name"] = item.Obj.Name,
                        ["outputs"] = JArray.FromObject(DescribeOutputs(item.Obj))
                    });
                }

                var result = new JObject { ["success"] = errors.Count == 0, ["objects"] = objects };
                if (errors.Count > 0) result["errors"] = new JArray(errors);
                return result.ToString(Formatting.None);
            });
        }

        /// <summary>Each output's name, type, counts and first ten values; the same for one object and for a list.</summary>
        private static List<object> DescribeOutputs(IGH_DocumentObject obj)
        {
            var outputs = new List<object>();
            IEnumerable<IGH_Param> outParams = obj is IGH_Component comp ? comp.Params.Output
                : obj is IGH_Param param ? new[] { param } : null;
            if (outParams == null) return outputs;

            foreach (var output in outParams)
            {
                var data = output.VolatileData.AllData(true).Take(10).Select(d => d?.ToString() ?? "null").ToList();
                outputs.Add(new
                {
                    name = output.Name,
                    type = output.TypeName,
                    count = output.VolatileDataCount,
                    branches = output.VolatileData.PathCount,
                    preview = data,
                    truncated = output.VolatileDataCount > 10
                });
            }
            return outputs;
        }
    }
}
