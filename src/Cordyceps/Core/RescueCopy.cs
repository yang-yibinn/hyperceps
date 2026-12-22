using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace Cordyceps.Core
{
    /// <summary>
    /// The host-free parts of gh_document(action='rescue'): where a rescue copy goes, what it is called,
    /// and the time limit on writing it. While one component holds Grasshopper, nothing on Rhino's main
    /// thread can save, but Hyperceps still runs on its own threads, and Grasshopper's own writer reads
    /// only settings, wires and stored values. Tried while scripts and a Solid Union held Grasshopper: the
    /// copy had the same 5,265 stored values as a normal save.
    /// </summary>
    internal static class RescueCopy
    {
        public const string FolderName = "Hyperceps Rescue";

        /// <summary>Well inside an AI app's limit of about a minute. Writing usually takes milliseconds.</summary>
        public static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

        private static readonly Regex OldStamp = new Regex(@"\s+RESCUE \d{4}-\d{2}-\d{2} \d{2}-\d{2}-\d{2}(\s+\(\d+\))?$", RegexOptions.CultureInvariant);

        /// <summary><c>TOWER RESCUE 2026-12-22 21-05-09.gh</c>, from the definition's file or, when it was never saved, its display name.</summary>
        public static string FileName(string filePath, string displayName, DateTime now)
        {
            var stem = string.IsNullOrWhiteSpace(filePath) ? (displayName ?? "").Trim().TrimEnd('*') : Path.GetFileNameWithoutExtension(filePath);
            stem = OldStamp.Replace(new string(stem.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch).ToArray()), "").Trim();
            if (stem.Length == 0) stem = "Unnamed";
            if (stem.Length > 120) stem = stem.Substring(0, 120).Trim();
            return $"{stem} RESCUE {now:yyyy-MM-dd HH-mm-ss}.gh";
        }

        /// <summary>Folders to try in order: beside the definition, where the user will look, then one in Documents.</summary>
        public static List<string> Folders(string filePath, string documents)
        {
            var folders = new List<string>();
            var own = string.IsNullOrWhiteSpace(filePath) ? null : Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(own)) folders.Add(own);
            if (!string.IsNullOrEmpty(documents)) folders.Add(Path.Combine(documents, FolderName));
            return folders;
        }

        /// <summary>A path nothing uses yet: a rescue copy never replaces a file.</summary>
        public static string FreePath(string folder, string fileName, Func<string, bool> exists)
        {
            var path = Path.Combine(folder, fileName);
            for (int n = 2; exists(path); n++)
                path = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(fileName)} ({n}){Path.GetExtension(fileName)}");
            return path;
        }

        /// <summary>
        /// Runs <paramref name="work"/> on a thread of its own and waits at most <paramref name="limit"/>.
        /// False when it isn't finished by then: a plug-in's component may insist on Rhino's main thread to
        /// save itself, which would wait as long as Grasshopper is stuck.
        /// </summary>
        public static bool RunWithLimit(Action work, TimeSpan limit)
        {
            ExceptionDispatchInfo failed = null;
            var thread = new Thread(() =>
            {
                try { work(); }
                catch (Exception ex) { failed = ExceptionDispatchInfo.Capture(ex); }
            })
            { IsBackground = true, Name = "Hyperceps rescue copy" };
            if (OperatingSystem.IsWindows()) thread.SetApartmentState(ApartmentState.STA); // as Rhino's main thread
            thread.Start();
            if (!thread.Join(limit)) return false;
            failed?.Throw();
            return true;
        }

        /// <summary>What to do with the copy.</summary>
        public static string Next(bool stuck) => stuck
            ? "Tell the user where the copy is. It holds the whole canvas as it is now, with stored values, but not the Rhino model. "
              + "Before opening it, turn the solver off (Solution menu, Disable Solver), or the same component runs again."
            : "Tell the user where the copy is. The definition's own file is unchanged, and the Rhino model isn't in the copy.";
    }
}
