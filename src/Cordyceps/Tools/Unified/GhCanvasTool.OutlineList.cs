using System;
using System.Collections.Generic;
using Cordyceps.Core;
using Cordyceps.Core.Outline;
using Cordyceps.Tools.Batch;
using Grasshopper.Kernel;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Cordyceps.Tools.Unified
{
    /// <summary>
    /// gh_canvas(action='outline', id='[...]'): what is around several objects, in one view that shows
    /// each object once. In a real session an agent read 95 objects one call at a time, often
    /// neighbours whose replies repeated each other.
    /// </summary>
    public partial class GhCanvasTool
    {
        /// <summary>Names that don't resolve are listed in <c>errors</c> beside what was found, as tree and settings do.</summary>
        private static JObject OutlineAroundList(GH_Document doc, OutlineModel model, IReadOnlyList<string> ids, int depth)
        {
            var names = new ObjectNames(doc);
            var centers = new List<OutlineNode>();
            var errors = new List<string>();
            for (int i = 0; i < ids.Count; i++)
            {
                string why = null;
                if (!Guid.TryParse(ids[i], out var guid) && !names.TryResolve(ids[i], out guid, out why))
                {
                    errors.Add($"id[{i}]: {why ?? $"no object named '{ids[i]}'"}");
                    continue;
                }
                var key = guid.ToString("D");
                if (model.NodeById.TryGetValue(key, out var node))
                {
                    if (!centers.Contains(node)) centers.Add(node);
                }
                else if (model.GroupById.TryGetValue(key, out var g))
                    errors.Add($"id[{i}]: '{ids[i]}' is a group; open it with group= (also a JSON list), e.g. group='{(string.IsNullOrWhiteSpace(g.Name) ? g.ShortId : g.Name)}'");
                else
                    errors.Add($"id[{i}]: Component not found: {ids[i]}");
            }

            var result = centers.Count > 0
                ? CanvasOutline.Around(model, centers, depth)
                : new JObject { ["success"] = false };
            if (errors.Count > 0)
            {
                result["success"] = false;
                result["errors"] = new JArray(errors);
            }
            return result;
        }
    }
}
