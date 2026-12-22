using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Cordyceps.Core
{
    /// <summary>
    /// An <c>id</c> that may be one object name or a JSON list of them, for the actions that read several
    /// objects in one call (settings, outputs, outline). Host-free, unit-tested.
    /// </summary>
    internal static class IdList
    {
        public const int MaxItems = 50;

        /// <summary>
        /// True when the text is meant as a list, for actions whose single-object reply keeps its own shape.
        /// A nickname such as "[A] CURVES" is still one name.
        /// </summary>
        public static bool IsList(string id)
        {
            var text = id?.Trim() ?? "";
            return text.StartsWith("[", StringComparison.Ordinal) && text.EndsWith("]", StringComparison.Ordinal);
        }

        /// <summary>The names in <paramref name="id"/>, or null with an error that starts with the action's name.</summary>
        public static List<string> Parse(string id, string action, out string error)
        {
            error = null;
            var text = id?.Trim();
            if (string.IsNullOrEmpty(text))
            {
                error = $"{action} needs 'id' as an object name, ID or JSON list of them";
                return null;
            }
            if (!text.StartsWith("[", StringComparison.Ordinal))
                return new List<string> { text };

            try
            {
                using var json = JsonDocument.Parse(text);
                var array = json.RootElement;
                if (array.GetArrayLength() > MaxItems)
                {
                    error = $"{action} accepts at most {MaxItems} objects per call";
                    return null;
                }
                var names = new List<string>();
                foreach (var item in array.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(item.GetString()))
                    {
                        error = $"id[{names.Count}] must be a non-empty object name or ID";
                        return null;
                    }
                    names.Add(item.GetString().Trim());
                }
                if (names.Count > 0) return names;
                error = $"{action} needs at least one object in 'id'";
            }
            catch (JsonException)
            {
                error = $"{action} expects a JSON list of strings, e.g. [\"LOWER\", \"UPPER\"]";
            }
            return null;
        }
    }
}
