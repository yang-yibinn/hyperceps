using System.Linq;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Components;

namespace Cordyceps.Tools.Unified
{
    /// <summary>What a full recompute does to Data Dams (the wording is in Core/DataDamNote).</summary>
    public partial class GhDocumentTool
    {
        /// <summary>
        /// The Data Dams a recompute releases. None while the solver is off, because nothing solves; and
        /// none in a cluster editor, where the recompute only expires the cluster's source objects.
        /// </summary>
        private static int DamsReleasedByRecompute(GH_Document doc)
        {
            if (doc.Owner != null || !doc.Enabled || !GH_Document.EnableSolutions) return 0;
            return doc.Objects.OfType<GH_DataDamComponent>().Count(dam => !dam.Locked);
        }
    }
}
