using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Cordyceps.Core;
using GH_IO.Serialization;
using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Cordyceps.Tools.Unified
{
    /// <summary>
    /// gh_document(action='rescue'): save a separate copy of the open definitions even while Grasshopper is
    /// stuck in a long solve. It must never wait for Rhino's main thread, so while Grasshopper is busy
    /// nothing here goes through ExecuteOnUiThread. That is safe enough only because the main thread is
    /// held: nobody can edit the canvas, and solving changes computed data, which isn't written.
    /// </summary>
    public partial class GhDocumentTool
    {
        private static readonly object RescueGate = new object();

        private string ActionRescue()
        {
            if (!Monitor.TryEnter(RescueGate))
                return ToolHelpers.ErrorResponse("A rescue copy is already being written; wait for its answer.");
            try
            {
                var copies = new ConcurrentQueue<JObject>();
                var problems = new ConcurrentQueue<string>();
                var stuck = new ConcurrentQueue<string>();

                var status = SolverState.Shared.Derive();
                bool busy = HostBusyGate.IsBusy(status, DateTime.UtcNow);
                if (!busy)
                {
                    try { _context.ExecuteOnUiThread(() => RescueAll(status, copies, problems, stuck)); }
                    catch (HostBusyException) { busy = true; status = SolverState.Shared.Derive(); }
                }
                if (busy && !RescueCopy.RunWithLimit(() => RescueAll(status, copies, problems, stuck), RescueCopy.Limit))
                    problems.Enqueue($"stopped waiting after {RescueCopy.Limit.TotalSeconds:0} s: a component probably needs Rhino's main thread to save itself. "
                                     + "A copy may still appear beside the definition once Grasshopper is free");

                var reply = new JObject { ["success"] = copies.Count > 0 && problems.Count == 0, ["copies"] = new JArray(copies.ToArray<object>()) };
                if (problems.Count > 0)
                    reply["error"] = (copies.Count == 0 ? "No copy was saved: " : "Not everything was saved: ") + string.Join("; ", problems);
                if (busy && stuck.Count > 0) reply["stuckOn"] = new JArray(stuck.ToArray<object>());
                if (busy && status.SolvingSince.HasValue) reply["solvingFor"] = HostBusyGate.Duration(DateTime.UtcNow - status.SolvingSince.Value);
                if (copies.Count > 0) reply["next"] = RescueCopy.Next(busy);
                return reply.ToString(Formatting.None);
            }
            finally { Monitor.Exit(RescueGate); }
        }

        /// <summary>The definition that is solving (or in front) first, then every other open one with unsaved changes: closing Rhino would lose them all.</summary>
        private static void RescueAll(HostStatus status, ConcurrentQueue<JObject> copies, ConcurrentQueue<string> problems, ConcurrentQueue<string> stuck)
        {
            var open = Instances.DocumentServer?.OfType<GH_Document>().ToList() ?? new List<GH_Document>();
            var first = open.FirstOrDefault(d => status.SolvingDocumentId.HasValue && d.DocumentID == status.SolvingDocumentId.Value) ?? Instances.ActiveCanvas?.Document;
            var docs = new List<GH_Document>();
            if (first != null)
            {
                docs.Add(first);
                // In a cluster editor, the definition that holds the cluster matters as much as the cluster.
                for (var owner = first.Owner?.OwnerDocument(); owner != null && !docs.Contains(owner); owner = owner.Owner?.OwnerDocument())
                    docs.Add(owner);
            }
            docs.AddRange(open.Where(d => d.IsModified && !docs.Contains(d)));
            if (docs.Count == 0) { problems.Enqueue("no Grasshopper definition is open"); return; }

            foreach (var doc in docs)
            {
                foreach (var name in Computing(doc)) stuck.Enqueue(name);
                var label = (doc.DisplayName ?? "").TrimEnd('*');
                try { copies.Enqueue(WriteRescue(doc, label, problems)); }
                catch (Exception ex) when (!(ex is OutOfMemoryException)) { problems.Enqueue($"'{label}': {ex.Message}"); }
            }
        }

        /// <summary>What is running right now: "3f2a9c1e Solid Union [MASSING]".</summary>
        private static IEnumerable<string> Computing(GH_Document doc)
        {
            var objects = doc.Objects.ToList();
            foreach (var obj in objects.OfType<IGH_ActiveObject>().Where(o => o.Phase == GH_SolutionPhase.Computing).Take(5))
            {
                var group = objects.OfType<GH_Group>().FirstOrDefault(g => g.ObjectIDs.Contains(obj.InstanceGuid));
                yield return obj.InstanceGuid.ToString("D").Substring(0, 8) + " " + obj.Name
                    + (string.IsNullOrWhiteSpace(obj.NickName) || obj.NickName == obj.Name ? "" : $" \"{obj.NickName}\"")
                    + (string.IsNullOrWhiteSpace(group?.NickName) ? "" : $" [{group.NickName}]");
            }
        }

        private static JObject WriteRescue(GH_Document doc, string label, ConcurrentQueue<string> problems)
        {
            var archive = new GH_Archive();
            if (!archive.AppendObject(doc, "Definition")) throw new IOException("Grasshopper couldn't write the definition");

            string path = null, why = null;
            var fileName = RescueCopy.FileName(doc.FilePath, label, DateTime.Now);
            foreach (var folder in RescueCopy.Folders(doc.FilePath, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)))
            {
                try
                {
                    Directory.CreateDirectory(folder);
                    var candidate = RescueCopy.FreePath(folder, fileName, File.Exists);
                    if (archive.WriteToFile(candidate, false, false) && File.Exists(candidate)) { path = candidate; break; }
                    why = $"Grasshopper couldn't write to {folder}";
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException)
                {
                    why = ex.Message;
                }
            }
            if (path == null) throw new IOException(why ?? "no folder to write to");

            // Read it back: a copy nobody can open is worse than none.
            int expected = doc.ObjectCount, found = ObjectsIn(path);
            if (found != expected)
                problems.Enqueue($"'{label}': the copy {path} {(found < 0 ? "can't be read back" : $"holds {found} of {expected} objects")}, so don't rely on it");
            return new JObject { ["definition"] = label, ["file"] = path, ["objects"] = found };
        }

        /// <summary>How many objects a saved definition holds, from the file alone (nothing is created), or -1 when it can't be read.</summary>
        private static int ObjectsIn(string path)
        {
            var archive = new GH_Archive();
            if (!archive.ReadFromFile(path)) return -1;
            var objects = archive.GetRootNode.FindChunk("Definition")?.FindChunk("DefinitionObjects");
            int count = -1;
            return objects != null && objects.TryGetInt32("ObjectCount", ref count) ? count : -1;
        }
    }
}
