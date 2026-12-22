using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using Newtonsoft.Json.Linq;

namespace Cordyceps.Core
{
    /// <summary>Read the two built-in settings without a dependency on Rhino's component assemblies.</summary>
    internal static class ComponentSettings
    {
        // These are native component type IDs, never the IDs of objects on a user's canvas.
        private static readonly Guid Expression = new("9df5e896-552d-4c8c-b9ca-4fc147ffa022");
        private static readonly Guid PointOnCurve = new("7f6a9d34-0470-4bb7-aadd-07496bcbe572");
        private const int MaxTargets = 50;

        public static List<string> ParseTargets(string id, out string error)
        {
            error = null;
            var text = id?.Trim();
            if (string.IsNullOrEmpty(text))
            {
                error = "settings needs 'id' as an object name, ID or JSON list of them";
                return null;
            }
            if (!text.StartsWith("[", StringComparison.Ordinal))
                return new List<string> { text };

            try
            {
                using var json = JsonDocument.Parse(text);
                var array = json.RootElement;
                if (array.GetArrayLength() > MaxTargets)
                {
                    error = $"settings accepts at most {MaxTargets} objects per call";
                    return null;
                }
                var targets = new List<string>();
                foreach (var item in array.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(item.GetString()))
                    {
                        error = $"id[{targets.Count}] must be a non-empty object name or ID";
                        return null;
                    }
                    targets.Add(item.GetString().Trim());
                }
                if (targets.Count > 0) return targets;
                error = "settings needs at least one object in 'id'";
            }
            catch (JsonException)
            {
                error = "settings expects a JSON list of strings, e.g. [\"LOWER\", \"UPPER\"]";
            }
            return null;
        }

        // Only fixed public getters on the two native types. Never interpret input as a
        // property name, evaluate an expression or fall back to a computed output.
        public static JObject Read(Guid componentGuid, object component, out string error)
        {
            error = null;
            bool formula = componentGuid == Expression;
            if (!formula && componentGuid != PointOnCurve)
            {
                error = "settings supports only Expression and Point On Curve";
                return null;
            }

            string property = formula ? "Expression" : "Parameter";
            try
            {
                var getter = component.GetType().GetProperty(property, BindingFlags.Instance | BindingFlags.Public);
                if (getter?.GetGetMethod() != null && getter.GetIndexParameters().Length == 0 &&
                    getter.PropertyType == (formula ? typeof(string) : typeof(double)))
                {
                    var value = getter.GetValue(component);
                    if (value is string text) return new JObject { ["expression"] = text };
                    if (value is double t && double.IsFinite(t)) return new JObject { ["parameter"] = t };
                }
            }
            catch (Exception ex) when (ex is TargetInvocationException or MemberAccessException or AmbiguousMatchException)
            {
                // A different host version may lack a usable getter. Keep the other results.
            }
            error = $"Cannot read the {property} setting from this component";
            return null;
        }
    }
}
