using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace NamedNPCProperty;

// No fuzzy/first-name matching: a name is an ownership instruction, so ambiguity is rejected.
internal sealed class PropertyNames
{
    private readonly Dictionary<string, HashSet<int>> names = new(StringComparer.OrdinalIgnoreCase);
    internal static string Normalize(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        // Avoid a regex and a new string for already canonical map labels.
        StringBuilder? result = null;
        bool space = true;
        for (int i = 0; i < value.Length; i++)
        {
            char ch = value[i];
            bool whitespace = char.IsWhiteSpace(ch);
            bool skip = whitespace && (space || i == value.Length - 1);
            char normalized = whitespace ? ' ' : ch switch { '\u2013' or '\u2014' => '-', '\u2019' => '\'', _ => ch };
            if (skip || normalized != ch) result ??= new StringBuilder(value.Length).Append(value, 0, i);
            if (!skip) result?.Append(normalized);
            space = whitespace;
        }
        if (result == null) return value;
        if (result.Length > 0 && result[result.Length - 1] == ' ') result.Length--;
        return result.ToString();
    }

    internal static bool BelongsTo(string label, string root) =>
        label.StartsWith(root, StringComparison.OrdinalIgnoreCase) &&
        (label.Length == root.Length || (label.Length >= root.Length + 3 &&
         string.CompareOrdinal(label, root.Length, " - ", 0, 3) == 0));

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
        owner = 0;
        ambiguous = false;
        bool found = false;
        // A full name must end at a supported separator. Check every candidate
        // so overlapping names (including possessives) still fail closed.
        for (int i = 1; i < text.Length - 2; i++)
        {
            bool separator = text[i] == '\'' && (text[i + 1] == ' ' ||
                ((text[i + 1] == 's' || text[i + 1] == 'S') && text[i + 2] == ' ')) ||
                text[i] == ' ' && text[i + 1] == '-' && text[i + 2] == ' ';
            if (!separator || !names.TryGetValue(text.Substring(0, i), out var ids)) continue;
            foreach (int candidate in ids)
            {
                if (found && candidate != owner) { ambiguous = true; owner = 0; return false; }
                owner = candidate;
                found = true;
            }
        }
        return found;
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
