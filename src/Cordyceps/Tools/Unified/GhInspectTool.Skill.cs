using System;
using Cordyceps.Core;

namespace Cordyceps.Tools.Unified
{
    /// <summary>
    /// <c>gh_inspect(action='skill')</c> gives every client the guide embedded in this build; with
    /// <c>topic</c>, only the parts a task needs (Core/SkillTopics).
    /// </summary>
    public partial class GhInspectTool
    {
        private static readonly Lazy<string> _skillMarkdown =
            new Lazy<string>(() => SkillText.LoadEmbedded(typeof(GhInspectTool).Assembly));

        private static readonly Lazy<string> _skill =
            new Lazy<string>(() => SkillText.ForAgent(_skillMarkdown.Value));

        /// <summary>
        /// Plain text like <c>action='help'</c>, so the guide reads as markdown rather than escaped JSON.
        /// Like the connection probe it never touches the document or the UI thread, so it answers while
        /// Grasshopper is busy. Without a topic the answer is the whole guide, as before.
        /// </summary>
        private string ActionSkill(string topic)
        {
            if (string.IsNullOrWhiteSpace(topic))
                return _skill.Value ?? NoSkill();

            var text = SkillTopics.ForAgent(_skillMarkdown.Value, topic, out var error);
            if (error != null) return ToolHelpers.ErrorResponse(error);
            return text ?? NoSkill();
        }

        private static string NoSkill()
            => ToolHelpers.ErrorResponse(
                "This build of Hyperceps carries no copy of the skill. Get hyperceps-skill.zip from "
                + SkillPairing.ReleasesUrl + " instead.");
    }
}
