using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NamedNPCProperty;

public sealed class PropertyRule
{
    public string Name = "";
    public List<string> Owners = new();
    public bool PlayerOwned;
    public bool PublicAccess;

    internal const int MaxRules = 4096, MaxOwners = 1024;

    internal static PropertyRule Create(string label, IEnumerable<string> owners, bool playerOwned, bool publicAccess)
    {
        string name = PropertyNames.Normalize(label);
        if (name.Length == 0 || name.Length > 200) throw new InvalidDataException("Enter a property name (up to 200 characters).");
        if (owners == null) throw new InvalidDataException("Property owners must be a list of full NPC names.");
        var selected = owners.Select(PropertyNames.Normalize).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (selected.Count > MaxOwners || selected.Any(n => n.Length == 0 || n.Length > 200))
            throw new InvalidDataException("Each owner needs a full NPC name of 1-200 characters (maximum 1024 owners).");
        if (selected.Count == 0 && !playerOwned) throw new InvalidDataException("Select the player or at least one NPC owner.");
        return new PropertyRule { Name = name, Owners = selected, PlayerOwned = playerOwned, PublicAccess = publicAccess };
    }

    internal static void ApplyEdit(List<PropertyRule> next, PropertyRule rule, string? previousName)
    {
        string previous = PropertyNames.Normalize(previousName ?? rule.Name);
        bool renaming = !previous.Equals(rule.Name, StringComparison.OrdinalIgnoreCase);
        if (renaming && next.Any(r => r.Name.Equals(rule.Name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("That property already has a mapping. Select it to edit its settings.");
        next.RemoveAll(r => r.Name.Equals(previous, StringComparison.OrdinalIgnoreCase));
        next.Add(rule);
    }

    internal static void Write(BinaryWriter writer, IReadOnlyList<PropertyRule> rules)
    {
        writer.Write(3);
        writer.Write(rules.Count);
        foreach (var rule in rules)
        {
            writer.Write(rule.Name);
            writer.Write(rule.Owners.Count);
            foreach (string owner in rule.Owners) writer.Write(owner);
            writer.Write(rule.PlayerOwned);
            writer.Write(rule.PublicAccess);
        }
    }

    internal static List<PropertyRule> Read(BinaryReader reader)
    {
        int version = reader.ReadInt32();
        if (version < 1 || version > 3) throw new InvalidDataException("Unsupported Named NPC Property data version.");
        int count = reader.ReadInt32();
        if (count < 0 || count > MaxRules) throw new InvalidDataException("Invalid named-property count.");
        var rules = new List<PropertyRule>(count);
        for (int i = 0; i < count; i++)
        {
            var rule = new PropertyRule { Name = PropertyNames.Normalize(reader.ReadString()) };
            int ownerCount = reader.ReadInt32();
            if (ownerCount < 0 || ownerCount > MaxOwners) throw new InvalidDataException("Invalid property-owner count.");
            for (int n = 0; n < ownerCount; n++) rule.Owners.Add(PropertyNames.Normalize(reader.ReadString()));
            rule.PlayerOwned = version >= 2 && reader.ReadBoolean();
            rule.PublicAccess = version >= 3 && reader.ReadBoolean();
            rules.Add(rule);
        }
        return rules;
    }
}

// Replace the ordered save list and its lookup together. A full room label is
// tested before its ancestors, independently for each scope.
internal sealed class PropertyRuleIndex
{
    internal static readonly PropertyRuleIndex Empty = new(Array.Empty<PropertyRule>());
    internal readonly IReadOnlyList<PropertyRule> Rules;
    private readonly Dictionary<string, PropertyRule> byName = new(StringComparer.OrdinalIgnoreCase);

    internal PropertyRuleIndex(IReadOnlyList<PropertyRule> rules)
    {
        if (rules.Count > PropertyRule.MaxRules) throw new InvalidDataException("Too many property mappings (maximum 4096).");
        Rules = rules;
        foreach (var rule in rules)
            if (rule.Name.Length == 0 || !byName.TryAdd(rule.Name, rule))
                throw new InvalidDataException("Property names must be nonempty and unique.");
    }

    internal bool Contains(string name) => byName.ContainsKey(name);

    internal PropertyRule? Match(string label)
    {
        if (byName.Count == 0) return null;
        string name = PropertyNames.Normalize(label);
        if (byName.TryGetValue(name, out var exact)) return exact;
        for (int i = name.Length - 3; i > 0; i--)
            if (name[i] == ' ' && name[i + 1] == '-' && name[i + 2] == ' ' &&
                byName.TryGetValue(name.Substring(0, i), out var parent)) return parent;
        return null;
    }
}
