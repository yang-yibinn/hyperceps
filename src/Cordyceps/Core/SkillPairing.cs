using System;

namespace Cordyceps.Core
{
    /// <summary>
    /// The running plugin supplies the guide to every client. The embedded guide and optional
    /// standalone skill share one source and version, checked by SkillPairingTests.
    /// </summary>
    public static class SkillPairing
    {
        public const string SkillName = "hyperceps";
        public const string ReleasesUrl = "https://github.com/yang-yibinn/hyperceps/releases";
        public const string SkillZip = "hyperceps-skill.zip";

        /// <summary>The start of the line in SKILL.md that names the plugin version the skill is for.</summary>
        public const string SkillVersionLine = "This skill is for Hyperceps ";

        /// <summary>The release number without the build stamp: "1.0.0+build20261014..." gives "1.0.0".</summary>
        public static string ReleaseVersion(string version)
        {
            if (string.IsNullOrWhiteSpace(version)) return BuildVersion.Unknown;
            var v = version.Trim();
            int plus = v.IndexOf('+');
            return plus > 0 ? v.Substring(0, plus) : v;
        }

        /// <summary>
        /// Keep the guide call first. A standalone copy can be stale even at the same release version.
        /// </summary>
        public static string Header(string version)
        {
            var v = ReleaseVersion(version);
            return $"Hyperceps {v}: MCP control of Grasshopper (parametric 3D design). Built from Cordyceps by Brooks Talley." + Environment.NewLine
                + Environment.NewLine
                + $"GUIDE FIRST: before working on the canvas, call {SkillText.ReadCall} once per conversation" + Environment.NewLine
                + "for questions, or topic='edit' before changes (add ',scripts' or ',sweep' when needed)." + Environment.NewLine
                + "Use the running plugin's guide even if a local skill is installed." + Environment.NewLine
                + "For a connection check alone, skip the guide and call gh_inspect(action='connection')." + Environment.NewLine
                + Environment.NewLine;
        }
    }
}
