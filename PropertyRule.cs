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

    internal static PropertyRule? Match(IEnumerable<PropertyRule> rules, string zone)
    {
        string label = PropertyNames.Normalize(zone);
        return rules.Where(r => label.Equals(PropertyNames.Normalize(r.Name), StringComparison.OrdinalIgnoreCase) ||
                label.StartsWith(PropertyNames.Normalize(r.Name) + " - ", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(r => PropertyNames.Normalize(r.Name).Length).FirstOrDefault();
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
        if (count < 0 || count > 4096) throw new InvalidDataException("Invalid named-property count.");
        var rules = new List<PropertyRule>();
        for (int i = 0; i < count; i++)
        {
            var rule = new PropertyRule { Name = reader.ReadString() };
            int ownerCount = reader.ReadInt32();
            if (ownerCount < 0 || ownerCount > 1024) throw new InvalidDataException("Invalid property-owner count.");
            for (int n = 0; n < ownerCount; n++) rule.Owners.Add(reader.ReadString());
            rule.PlayerOwned = version >= 2 && reader.ReadBoolean();
            rule.PublicAccess = version >= 3 && reader.ReadBoolean();
            rules.Add(rule);
        }
        return rules;
    }
}
