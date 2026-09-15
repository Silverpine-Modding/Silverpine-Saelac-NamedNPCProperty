using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace NamedNPCProperty;

// No fuzzy/first-name matching: a name is an ownership instruction, so ambiguity is rejected.
internal sealed class PropertyNames
{
    private readonly Dictionary<string, HashSet<int>> names = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.Compiled);

    internal static string Normalize(string value) => Whitespace.Replace((value ?? "").Trim()
        .Replace('\u2013', '-').Replace('\u2014', '-').Replace('\u2019', '\''), " ");

    internal void Add(string name, int id)
    {
        string key = Normalize(name);
        if (key.Length == 0) return;
        if (!names.TryGetValue(key, out var ids)) names[key] = ids = new HashSet<int>();
        ids.Add(id);
    }

    internal bool TryFindNPC(string name, out int id)
    {
        id = 0;
        if (!names.TryGetValue(Normalize(name), out var ids) || ids.Count != 1) return false;
        id = ids.First();
        return true;
    }

    internal bool TryResolve(string label, out int owner, out bool ambiguous)
    {
        string text = Normalize(label);
        var matches = new HashSet<int>();
        foreach (var entry in names)
        {
            // Match the entire registered NPC name, then treat the remaining property/room
            // text as a label. This covers shops, taverns, garages, and custom place names.
            if (HasPropertyLabel(text, entry.Key + " - ") ||
                HasPropertyLabel(text, entry.Key + "'s ") ||
                HasPropertyLabel(text, entry.Key + "' "))
                matches.UnionWith(entry.Value);
        }
        ambiguous = matches.Count > 1;
        owner = matches.Count == 1 ? matches.First() : 0;
        return matches.Count == 1;
    }

    private static bool HasPropertyLabel(string text, string prefix) =>
        text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && text.Length > prefix.Length;

    internal static string GetPropertyName(string label, string npcName)
    {
        string text = Normalize(label), name = Normalize(npcName);
        // Keep the property segment in dash names: Hayden - House and Hayden - Garage
        // are separate buildings, while both can contain named subareas.
        foreach (string prefix in new[] { name + " - ", name + "'s ", name + "' " })
        {
            if (!HasPropertyLabel(text, prefix)) continue;
            int subarea = text.IndexOf(" - ", prefix.Length, StringComparison.Ordinal);
            return subarea < 0 ? text : text.Substring(0, subarea);
        }
        return text;
    }

    internal static string RenameForOwner(string property, string recipient, IEnumerable<string> knownOwners)
    {
        string text = Normalize(property), target = Normalize(recipient);
        foreach (string owner in knownOwners.Select(Normalize).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(n => n.Length))
            foreach (string separator in new[] { " - ", "'s ", "' " })
            {
                string prefix = owner + separator;
                if (HasPropertyLabel(text, prefix)) return target + (separator == " - " ? " - " : "'s ") + text.Substring(prefix.Length);
            }
        return target + " - " + text;
    }
}
