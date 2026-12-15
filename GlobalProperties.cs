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
    internal static PropertyRuleIndex Index { get; private set; } = PropertyRuleIndex.Empty;
    internal static IReadOnlyList<PropertyRule> Rules => Index.Rules;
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
        Index = PropertyRuleIndex.Empty;
        try
        {
            if (!File.Exists(filePath)) WriteRules(Rules);
            Reload();
        }
        catch (Exception ex) { ReportLoadError(ex); }
    }

    internal static void ReloadSafely(bool refresh = true)
    {
        try { Reload(refresh); }
        catch (Exception ex) { ReportLoadError(ex); }
    }

    private static void ReportLoadError(Exception ex)
    {
        Status = "Global mappings could not be loaded: " + ex.Message;
        Plugin.Log.LogWarning(Status + " Previously loaded global mappings are retained.");
    }

    internal static int Reload(bool refresh = true)
    {
        var next = ReadRules(); // Leave the active rules intact if parsing fails.
        Index = new PropertyRuleIndex(next);
        Status = $"Loaded {Rules.Count} global property mapping(s).";
        PropertyController.Dirty = true;
        if (refresh) PropertyController.Refresh();
        return Rules.Count;
    }

    internal static void SaveRule(string label, IEnumerable<string> owners, string? previousName = null, bool playerOwned = false, bool publicAccess = false)
    {
        var rule = PropertyRule.Create(label, owners, playerOwned, publicAccess);
        // Read before editing so manual file edits are retained and an invalid file
        // is never silently overwritten by the editor's last successful snapshot.
        var next = ReadRules();
        PropertyRule.ApplyEdit(next, rule, previousName);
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
        var validated = new PropertyRuleIndex(next);
        WriteRules(next); // Publish in memory only after the file is safely replaced.
        Index = validated;
        Status = $"Saved {Rules.Count} global property mapping(s). Changes apply across saves.";
        PropertyController.Dirty = true;
        PropertyController.Refresh();
    }

    private static List<PropertyRule> ReadRules()
    {
        if (string.IsNullOrEmpty(filePath)) throw new InvalidOperationException("Global property storage is not initialized.");
        if (!File.Exists(filePath)) return new List<PropertyRule>();
        if (new FileInfo(filePath).Length > 4 * 1024 * 1024) throw new InvalidDataException("The global property file exceeds 4 MB.");
        string json = File.ReadAllText(filePath, new UTF8Encoding(false, true));
        RequireSingleDocument(json);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var document = (Document?)new DataContractJsonSerializer(typeof(Document)).ReadObject(stream);
        if (document == null || document.Version != 1 || document.Properties == null)
            throw new InvalidDataException("The global property file needs version 1 and a properties list.");
        if (document.Properties.Count > PropertyRule.MaxRules) throw new InvalidDataException("Too many global property mappings (maximum 4096).");
        var next = document.Properties.Select(e => e == null ? throw new InvalidDataException("A global property entry cannot be null.") :
            PropertyRule.Create(e.Name, e.Owners, e.PlayerOwned, e.PublicAccess)).ToList();
        if (next.Select(r => r.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != next.Count)
            throw new InvalidDataException("Global property names must be unique.");
        return next;
    }

    // DataContractJsonSerializer accepts concatenated root objects on some
    // runtimes. Reject trailing data before an editor save can discard it.
    private static void RequireSingleDocument(string json)
    {
        int depth = 0;
        bool quoted = false, complete = false;
        for (int i = 0; i < json.Length; i++)
        {
            char c = json[i];
            if (quoted)
            {
                if (c == '\\') i++;
                else if (c == '"') quoted = false;
                continue;
            }
            if (char.IsWhiteSpace(c)) continue;
            if (complete || (depth == 0 && c != '{')) throw new InvalidDataException("Expected one global property document.");
            if (c == '"') quoted = true;
            else if (c == '{') depth++;
            else if (c == '}' && --depth == 0) complete = true;
        }
        if (!complete) throw new InvalidDataException("Incomplete global property document.");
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
