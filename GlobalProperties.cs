using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace NamedNPCProperty;

internal static class GlobalProperties
{
    private static string filePath = "";
    private static List<PropertyRule> rules = new();
    internal static IReadOnlyList<PropertyRule> Rules => rules;
    internal static string Status { get; private set; } = "";

    [DataContract]
    private sealed class Document
    {
        [DataMember(Name = "version", IsRequired = true, Order = 0)] public int Version = 1;
        [DataMember(Name = "properties", IsRequired = true, Order = 1)] public List<Entry> Properties = new();
    }

    [DataContract]
    private sealed class Entry
    {
        [DataMember(Name = "name", IsRequired = true, Order = 0)] public string Name = "";
        [DataMember(Name = "owners", IsRequired = true, Order = 1)] public List<string> Owners = new();
        [DataMember(Name = "playerOwned", Order = 2)] public bool PlayerOwned;
        [DataMember(Name = "publicAccess", Order = 3)] public bool PublicAccess;
    }

    internal static void Initialize(string path)
    {
        filePath = path;
        rules = new List<PropertyRule>();
        try
        {
            if (!File.Exists(filePath)) WriteRules(rules);
            Reload();
        }
        catch (Exception ex) { ReportLoadError(ex); }
    }

    internal static void ReloadSafely()
    {
        try { Reload(); }
        catch (Exception ex) { ReportLoadError(ex); }
    }

    private static void ReportLoadError(Exception ex)
    {
        Status = "Global mappings could not be loaded: " + ex.Message;
        Plugin.Log.LogWarning(Status + " Previously loaded global mappings are retained.");
    }

    internal static int Reload()
    {
        var next = ReadRules(); // Leave the active rules intact if parsing fails.
        rules = next;
        Status = $"Loaded {rules.Count} global property mapping(s).";
        PropertyController.Dirty = true;
        PropertyController.Refresh();
        return rules.Count;
    }

    internal static void SaveRule(string label, IEnumerable<string> owners, string? previousName = null, bool playerOwned = false, bool publicAccess = false)
    {
        var rule = Validate(label, owners, playerOwned, publicAccess);
        // Read before editing so manual file edits are retained and an invalid file
        // is never silently overwritten by the editor's last successful snapshot.
        var next = ReadRules();
        next.RemoveAll(r => r.Name.Equals(rule.Name, StringComparison.OrdinalIgnoreCase) ||
            (previousName != null && r.Name.Equals(PropertyNames.Normalize(previousName), StringComparison.OrdinalIgnoreCase)));
        next.Add(rule);
        Commit(next);
    }

    internal static void DeleteRule(string label)
    {
        var next = ReadRules();
        next.RemoveAll(r => r.Name.Equals(PropertyNames.Normalize(label), StringComparison.OrdinalIgnoreCase));
        Commit(next);
    }

    private static void Commit(List<PropertyRule> next)
    {
        if (next.Count > 4096) throw new InvalidDataException("Too many global property mappings (maximum 4096).");
        WriteRules(next); // Publish in memory only after the file is safely replaced.
        rules = next;
        Status = $"Saved {rules.Count} global property mapping(s). Changes apply across saves.";
        PropertyController.Dirty = true;
        PropertyController.Refresh();
    }

    private static PropertyRule Validate(string label, IEnumerable<string> owners, bool playerOwned, bool publicAccess)
    {
        string name = PropertyNames.Normalize(label);
        if (name.Length == 0 || name.Length > 200) throw new InvalidDataException("Enter a global property name (up to 200 characters).");
        if (owners == null) throw new InvalidDataException("Global property owners must be a list of full NPC names.");
        var selected = owners.Select(PropertyNames.Normalize).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (selected.Count > 1024 || selected.Any(n => n.Length == 0 || n.Length > 200))
            throw new InvalidDataException("Each global owner needs a full NPC name of 1-200 characters (maximum 1024 owners).");
        if (selected.Count == 0 && !playerOwned) throw new InvalidDataException("Select the player or at least one NPC owner.");
        return new PropertyRule { Name = name, Owners = selected, PlayerOwned = playerOwned, PublicAccess = publicAccess };
    }

    private static List<PropertyRule> ReadRules()
    {
        if (string.IsNullOrEmpty(filePath)) throw new InvalidOperationException("Global property storage is not initialized.");
        if (!File.Exists(filePath)) return new List<PropertyRule>();
        if (new FileInfo(filePath).Length > 4 * 1024 * 1024) throw new InvalidDataException("The global property file exceeds 4 MB.");
        using var stream = File.OpenRead(filePath);
        var document = (Document?)new DataContractJsonSerializer(typeof(Document)).ReadObject(stream);
        if (document == null || document.Version != 1 || document.Properties == null)
            throw new InvalidDataException("The global property file needs version 1 and a properties list.");
        if (document.Properties.Count > 4096) throw new InvalidDataException("Too many global property mappings (maximum 4096).");
        var next = document.Properties.Select(e => e == null ? throw new InvalidDataException("A global property entry cannot be null.") :
            Validate(e.Name, e.Owners, e.PlayerOwned, e.PublicAccess)).ToList();
        if (next.Select(r => r.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != next.Count)
            throw new InvalidDataException("Global property names must be unique.");
        return next;
    }

    private static void WriteRules(IReadOnlyList<PropertyRule> next)
    {
        if (string.IsNullOrEmpty(filePath)) throw new InvalidOperationException("Global property storage is not initialized.");
        var document = new Document { Properties = next.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .Select(r => new Entry { Name = r.Name, Owners = r.Owners.ToList(), PlayerOwned = r.PlayerOwned, PublicAccess = r.PublicAccess }).ToList() };
        using var stream = new MemoryStream();
        using (var writer = JsonReaderWriterFactory.CreateJsonWriter(stream, Encoding.UTF8, false, true, "  "))
            new DataContractJsonSerializer(typeof(Document)).WriteObject(writer, document);
        if (stream.Length > 4 * 1024 * 1024) throw new InvalidDataException("The global property file exceeds 4 MB.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
        string temporary = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, stream.ToArray());
            if (File.Exists(filePath)) File.Replace(temporary, filePath, null);
            else File.Move(temporary, filePath);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
