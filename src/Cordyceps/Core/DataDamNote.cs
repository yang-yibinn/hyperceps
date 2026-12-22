namespace Cordyceps.Core
{
    /// <summary>
    /// The line <c>gh_document(action='recompute')</c> adds when the definition has Data Dams. A full
    /// recompute pushes the current data through them, exactly as Grasshopper's own Recompute (F5) does,
    /// and the reply used to say nothing about it. In a benchmark run an agent recomputed halfway through
    /// a change, which left unfinished results after the dams, then told the user it had released none.
    /// Host-free so the wording can be unit-tested.
    /// </summary>
    public static class DataDamNote
    {
        /// <summary>The reply's field for the line.</summary>
        public const string Field = "dataDams";

        /// <summary>The line for this many Data Dams, or null when there are none.</summary>
        public static string ForRecompute(int dams)
        {
            if (dams <= 0) return null;
            return dams == 1
                ? "Released 1 Data Dam: everything after it now uses the current data. Tell the user if they didn't ask for that."
                : $"Released {dams} Data Dams: everything after them now uses the current data. Tell the user if they didn't ask for that.";
        }
    }
}
