using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace NamedNPCProperty;

internal static class PropertyController
{
    private const int PlayerNameToken = int.MinValue;
    private sealed class Area
    {
        internal readonly string Name, Building;
        internal readonly NPCName[] Owners;
        internal readonly bool PlayerOwned, PublicAccess;
        internal Area(string name, NPCName[] owners, bool playerOwned, bool publicAccess = false, string? building = null)
        { Name = name; Building = building ?? name; Owners = owners; PlayerOwned = playerOwned; PublicAccess = publicAccess; }
        internal bool SamePlot(Area other)
        {
            if (PlayerOwned != other.PlayerOwned || Owners.Length != other.Owners.Length) return false;
            for (int i = 0; i < Owners.Length; i++) if (Owners[i] != other.Owners[i]) return false;
            return true;
        }
    }
    private static readonly FieldInfo Registered = AccessTools.Field(typeof(MapZone), "registered");
    private static readonly FieldInfo ActiveConfrontation = AccessTools.Field(typeof(RoutineArgument_SeekPlayerAndTalk), "confrontation");
    private static Dictionary<Vector2Int, Area> tiles = new();
    private static Dictionary<Vector2Int, Area> scratch = new();
    private static readonly Dictionary<Vector2Int, string> lastLabels = new();
    private static readonly Dictionary<NPCName, string> lastNames = new();
    private static string lastPlayerName = "";
    private static bool discoverItems, rebuildRequired;
    private static readonly List<Vector2Int> addedTiles = new();
    private static readonly Dictionary<string, Area?> resolved = new(StringComparer.Ordinal);
    private static readonly Dictionary<NPCName, HashSet<Vector2Int>> ownerPositions = new();
    private static readonly HashSet<WorldItem> worldItems = new();
    private static readonly List<MonoBehaviour> destroyed = new();
    private static readonly HashSet<NPCName> batchAccess = new();
    private static IReadOnlyList<PropertyRule>? knownProperties, globalProperties;
    private static int playerTileCount;
    private static readonly Dictionary<Vector2Int, int> buildingComponents = new();
    private static readonly Dictionary<MonoBehaviour, OwnershipSnapshot> originals = new();
    private static readonly HashSet<Plot> generatedPlots = new();
    private static readonly HashSet<string> warnedNames = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> unmatchedZones = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> preservedZones = new(StringComparer.OrdinalIgnoreCase);
    private static int scannedTileCount;
    private static string lastRescan = "";
    private static GameObject? plotRoot;
    private static WorldInfoManager? world;
    private static float nextRefresh;
    private static bool refreshing;
    internal static bool Dirty = true;
    private static bool Ready => Plugin.EnabledSetting.Value && !SerializationManager.loadingSave &&
        WorldInfoManager.Instance != null && Player.Instance != null;
    internal static int Revision { get; private set; }

    internal static void Reset()
    {
        foreach (var original in originals.Values) original.Restore();
        originals.Clear();
        RemovePlots();
        tiles.Clear();
        scratch.Clear();
        lastLabels.Clear();
        lastNames.Clear();
        lastPlayerName = "";
        addedTiles.Clear();
        discoverItems = true;
        rebuildRequired = true;
        resolved.Clear();
        ownerPositions.Clear();
        destroyed.Clear();
        worldItems.Clear();
        batchAccess.Clear();
        knownProperties = globalProperties = null;
        playerTileCount = 0;
        Revision++;
        buildingComponents.Clear();
        warnedNames.Clear();
        unmatchedZones.Clear();
        preservedZones.Clear();
        scannedTileCount = 0;
        lastRescan = "";
        world = null;
        Dirty = true;
        nextRefresh = 0;
    }

    private static void RemovePlots()
    {
        // Destroy is deferred; remove from the native registry immediately.
        if (generatedPlots.Count != 0) Plot.allPlots.RemoveAll(generatedPlots.Contains);
        generatedPlots.Clear();
        if (plotRoot != null) UnityEngine.Object.Destroy(plotRoot);
        plotRoot = null;
    }

    internal static void AfterLoad()
    {
        GlobalProperties.ReloadSafely(refresh: false);
        Dirty = discoverItems = true;
        Refresh();
    }

    // Keep the periodic fallback for inspector edits and late custom NPCs. A
    // matching snapshot avoids resolving names, sorting owners or rebuilding UI
    // data. Compare the actual labels and positions, not just the registry count.
    private static bool Unchanged(Dictionary<Vector2Int, MapZone> registry)
    {
        if (lastPlayerName != Player.Instance.playerName) return false;
        int count = 0;
        foreach (var npc in NeuralNPC.neuralNPCs.Values)
        {
            if (npc == null || npc.npcName == NPCName.None || (npc.IsCustomNPC() && npc.GetComponent<CustomNPCHandler>() == null)) continue;
            if (!lastNames.TryGetValue(npc.npcName, out var name) || name != npc.GetFinalName()) return false;
            count++;
        }
        if (count != lastNames.Count) return false;
        count = 0;
        foreach (var entry in registry)
        {
            if (entry.Value == null || !entry.Value.gameObject.activeInHierarchy) continue;
            string label = entry.Value.zoneName;
            if (string.IsNullOrWhiteSpace(label) || label == "Outside") continue;
            if (!lastLabels.TryGetValue(entry.Key, out var name) || name != label) return false;
            count++;
        }
        return count == lastLabels.Count;
    }

    internal static void Refresh()
    {
        if (refreshing || !Ready) return;
        if (!ReferenceEquals(world, WorldInfoManager.Instance))
        {
            // A load prefix has already reset the previous world. Keep items
            // registered by Awake between that point and the first live scan.
            if (!ReferenceEquals(world, null)) Reset();
            world = WorldInfoManager.Instance;
            Dirty = discoverItems = rebuildRequired = true;
        }
        if (!Dirty && Time.unscaledTime < nextRefresh) return;
        refreshing = true;
        bool force = Dirty;
        Dirty = false;
        nextRefresh = Time.unscaledTime + 2f;
        try
        {
            var registry = (Dictionary<Vector2Int, MapZone>)Registered.GetValue(null)!;
            if (force || rebuildRequired || !Unchanged(registry)) Scan(registry);
            foreach (NPCName owner in ownerPositions.Keys)
                if (NeuralNPC.neuralNPCs.TryGetValue(owner, out var npc) && npc != null && npc.givenKeys)
                    world!.ownedPlots.Add(owner);
            if (discoverItems) DiscoverItems(tiles.Keys);
            else if (addedTiles.Count > 0) DiscoverItems(addedTiles);
            addedTiles.Clear();
            discoverItems = false;
            SyncAllObjects();
        }
        catch (Exception ex)
        {
            // A partial rebuild must be retried even if none of the labels change.
            rebuildRequired = discoverItems = true;
            Plugin.Log.LogError("Could not refresh named NPC property: " + ex);
        }
        finally { refreshing = false; }
    }

    private static void Scan(Dictionary<Vector2Int, MapZone> registry)
    {
        lastPlayerName = Player.Instance.playerName;
        lastNames.Clear();
        lastLabels.Clear();
        var names = new PropertyNames();
        var npcNames = new PropertyNames();
        names.Add(Player.Instance.playerName, PlayerNameToken);
        foreach (var npc in NeuralNPC.neuralNPCs.Values)
        {
            if (npc == null || npc.npcName == NPCName.None) continue;
            // A custom NPC can be registered before its content handler has finished initializing.
            if (npc.IsCustomNPC() && npc.GetComponent<CustomNPCHandler>() == null) continue;
            string display = npc.GetFinalName();
            lastNames[npc.npcName] = display;
            names.Add(display, (int)npc.npcName);
            npcNames.Add(display, (int)npc.npcName);
        }
        resolved.Clear();
        scratch.Clear();
        addedTiles.Clear();
        bool plotsChanged = rebuildRequired, buildingsChanged = rebuildRequired;
        int playerCount = 0;
        knownProperties = globalProperties = null;
        Revision++;
        var ruleAreas = new Dictionary<PropertyRule, Area>();
        unmatchedZones.Clear();
        preservedZones.Clear();
        scannedTileCount = 0;
        foreach (var entry in registry)
        {
            if (entry.Value == null || !entry.Value.gameObject.activeInHierarchy) continue;
            string label = entry.Value.zoneName ?? "";
            if (string.IsNullOrWhiteSpace(label) || label == "Outside") continue;
            scannedTileCount++;
            lastLabels[entry.Key] = label;
            if (!resolved.TryGetValue(label, out var area))
            {
                PropertyRule? rule = PropertyStore.Match(label);
                if (rule != null)
                {
                    if (!ruleAreas.TryGetValue(rule, out area))
                    {
                        var ids = new HashSet<NPCName>();
                        foreach (string ownerName in rule.Owners)
                            if (npcNames.TryFindNPC(ownerName, out int ownerId)) ids.Add((NPCName)ownerId);
                        var owners = ids.ToArray();
                        Array.Sort(owners);
                        // Permissions use the most specific rule. The building can
                        // encompass several rooms with different owners or locks.
                        area = new Area(rule.Name, owners, rule.PlayerOwned, rule.PublicAccess, BuildingForRule(rule.Name, names));
                        ruleAreas.Add(rule, area);
                    }
                }
                else if (VanillaProperties.Contains(label))
                {
                    // Existing world labels do not authorize replacing native object
                    // ownership. Explicit mappings/transfers above remain authoritative.
                    preservedZones.Add(PropertyNames.Normalize(label));
                    area = null;
                }
                else
                {
                    bool matched = names.TryResolve(label, out int id, out bool ambiguous);
                    bool playerOwned = id == PlayerNameToken;
                    area = matched ? new Area(PropertyNames.GetPropertyName(label, playerOwned ? Player.Instance.playerName : DisplayName((NPCName)id)),
                        playerOwned ? Array.Empty<NPCName>() : new[] { (NPCName)id }, playerOwned) : null;
                    if (ambiguous && warnedNames.Add(label))
                        Plugin.Log.LogWarning($"Skipped ambiguous property '{label}': more than one NPC matches. Use a unique full NPC name.");
                    if (!matched) unmatchedZones[PropertyNames.Normalize(label)] = ambiguous
                        ? "More than one character matches this name; assign owners explicitly."
                        : "No loaded NPC or player name matches; select an owner and apply a mapping.";
                }
                resolved[label] = area;
            }
            if (area == null) continue;
            scratch.Add(entry.Key, area);
            if (area.PlayerOwned) playerCount++;
            if (!tiles.TryGetValue(entry.Key, out var old))
            {
                plotsChanged = buildingsChanged = true;
                if (!discoverItems) addedTiles.Add(entry.Key);
            }
            else
            {
                if (!plotsChanged && !old.SamePlot(area)) plotsChanged = true;
                if (!buildingsChanged && !old.Building.Equals(area.Building, StringComparison.OrdinalIgnoreCase)) buildingsChanged = true;
            }
        }
        if (scratch.Count != tiles.Count) plotsChanged = buildingsChanged = true;
        (tiles, scratch) = (scratch, tiles);
        playerTileCount = playerCount;
        if (plotsChanged)
        {
            RebuildPlots();
            Plugin.Log.LogInfo($"Named property: {tiles.Count} tiles, {ownerPositions.Count} NPC owner(s), {playerTileCount} player-owned tiles.");
        }
        if (buildingsChanged) RebuildBuildingComponents();
        rebuildRequired = false;
    }

    private static string BuildingForRule(string name, PropertyNames names)
    {
        // Keep the property word in "Eveline - House", even for a separately
        // mapped bedroom inside an otherwise automatically detected house.
        if (names.TryResolve(name, out int id, out _))
            return PropertyNames.GetPropertyName(name, id == PlayerNameToken ? lastPlayerName : DisplayName((NPCName)id));

        // Arbitrary labels use the outermost mapped parent in either scope.
        // Without one, independent mappings remain separate properties.
        for (int i = name.IndexOf(" - ", StringComparison.Ordinal); i > 0; i = name.IndexOf(" - ", i + 1, StringComparison.Ordinal))
        {
            string parent = name.Substring(0, i);
            if (PropertyStore.Index.Contains(parent) || GlobalProperties.Index.Contains(parent)) return parent;
        }
        return name;
    }

    private static void RebuildPlots()
    {
        ownerPositions.Clear();
        if (tiles.Count == 0) { RemovePlots(); return; }
        if (plotRoot == null)
        {
            plotRoot = new GameObject("NamedNPCProperty.RuntimePlots") { hideFlags = HideFlags.DontSave };
            plotRoot.transform.SetParent(world!.transform, false);
        }
        // Rectangles never overlap. Their lower-left coordinates are unique,
        // so one construction edit needn't destroy every other building's Plot.
        var reusable = new Dictionary<Vector2Int, Plot>();
        generatedPlots.RemoveWhere(plot => plot == null);
        foreach (var plot in generatedPlots)
            reusable[new Vector2Int(plot.bounds.xMin, plot.bounds.yMin)] = plot;
        // Compact boxes share the same owners and player access. The building
        // boundaries used for knocking are independent of the overlay boxes.
        var groups = new Dictionary<(string owners, bool player), (NPCName[] owners, List<Vector2Int> positions)>();
        var areaGroups = new Dictionary<Area, List<Vector2Int>>();
        foreach (var entry in tiles)
        {
            var area = entry.Value;
            if (!areaGroups.TryGetValue(area, out var groupPositions))
            {
                var key = (string.Join("_", area.Owners.Select(n => (int)n)), area.PlayerOwned);
                if (!groups.TryGetValue(key, out var group))
                    groups.Add(key, group = (area.Owners, new List<Vector2Int>()));
                areaGroups.Add(area, groupPositions = group.positions);
            }
            groupPositions.Add(entry.Key);
            foreach (var owner in area.Owners)
            {
                if (!ownerPositions.TryGetValue(owner, out var positions)) ownerPositions.Add(owner, positions = new());
                positions.Add(entry.Key);
            }
        }
        foreach (var group in groups)
        {
            foreach (var bounds in PropertyRectangles.Build(group.Value.positions))
            {
                var corner = new Vector2Int(bounds.xMin, bounds.yMin);
                bool created = false;
                if (!reusable.Remove(corner, out var plot))
                {
                    created = true;
                    var go = new GameObject();
                    go.transform.SetParent(plotRoot.transform, false);
                    plot = go.AddComponent<Plot>();
                    generatedPlots.Add(plot);
                }
                // NPCName.None is reserved for the native shed.
                var owners = group.Value.owners;
                if (created || plot.owners == null || plot.owners.Count != owners.Length || !SameOwners(plot.owners, owners))
                {
                    plot.gameObject.name = $"Property.{group.Key.owners}.{bounds.xMin}.{bounds.yMin}";
                    plot.owners = new List<NPCName>(owners);
                }
                plot.bounds = bounds;
            }
        }
        foreach (var obsolete in reusable.Values)
        {
            generatedPlots.Remove(obsolete);
            Plot.allPlots.Remove(obsolete);
            UnityEngine.Object.Destroy(obsolete.gameObject);
        }
    }

    internal static bool TryOwner(Vector2Int position, out NPCName owner)
    {
        bool found = TryOwners(position, out var owners);
        owner = found && owners.Length > 0 ? owners[0] : NPCName.None;
        return found && owners.Length > 0;
    }

    internal static bool TryOwners(Vector2Int position, out NPCName[] owners)
    {
        Refresh();
        owners = Array.Empty<NPCName>();
        if (!Ready || !tiles.TryGetValue(position, out var found)) return false;
        owners = found.Owners;
        return true;
    }

    internal static bool HasProperty(NPCName owner)
    {
        Refresh();
        return Ready && ownerPositions.ContainsKey(owner);
    }

    internal static bool HasPropertyOverrides(NPCName owner)
    {
        Refresh();
        if (!Ready || tiles.Count == 0) return false;
        if (ownerPositions.ContainsKey(owner)) return true;
        // A native plot may still overlap a transferred tile. Probe the smaller
        // set so native NPCs without named land don't repeatedly scan the map.
        foreach (var plot in Plot.allPlots)
        {
            if (plot == null || generatedPlots.Contains(plot) || plot.owners == null || !plot.owners.Contains(owner)) continue;
            var bounds = plot.bounds;
            if ((long)(bounds.xMax - bounds.xMin) * (bounds.yMax - bounds.yMin) <= tiles.Count)
            {
                for (int y = bounds.yMin; y < bounds.yMax; y++)
                    for (int x = bounds.xMin; x < bounds.xMax; x++)
                        if (tiles.ContainsKey(new Vector2Int(x, y)) && bounds.Contains(new Vector3Int(x, y, 0))) return true;
            }
            else foreach (var p in tiles.Keys) if (bounds.Contains(new Vector3Int(p.x, p.y, 0))) return true;
        }
        return false;
    }

    internal static bool PlayerOwns(Vector2Int position)
    {
        Refresh();
        return Ready && tiles.TryGetValue(position, out var area) && area.PlayerOwned;
    }

    internal static bool CanPlayerAccess(Vector2Int position) => CanPlayerAccess(position, out _);

    internal static bool CanPlayerAccess(Vector2Int position, out bool managed)
    {
        Refresh();
        managed = false;
        if (!Ready || !tiles.TryGetValue(position, out var area)) return false;
        managed = true;
        return area.PlayerOwned || HasAccess(area.Owners);
    }

    // Public entry is separate from permission to build, sleep, or take furniture.
    internal static bool IsPublic(Vector2Int position)
    {
        Refresh();
        return Ready && tiles.TryGetValue(position, out var area) && area.PublicAccess;
    }

    internal static IReadOnlyList<PropertyRule> KnownProperties(bool global = false)
    {
        Refresh();
        if (SerializationManager.loadingSave || WorldInfoManager.Instance == null || Player.Instance == null) return Array.Empty<PropertyRule>();
        if (!Plugin.EnabledSetting.Value) return global ? GlobalProperties.Rules : PropertyStore.Rules;
        var cached = global ? globalProperties : knownProperties;
        if (cached != null) return cached;
        return BuildKnownProperties(global);
    }

    private static IReadOnlyList<PropertyRule> BuildKnownProperties(bool global)
    {
        var result = new Dictionary<string, PropertyRule>(StringComparer.OrdinalIgnoreCase);
        foreach (var area in resolved.Values)
        {
            if (area == null || result.ContainsKey(area.Name)) continue;
            result.Add(area.Name, new PropertyRule { Name = area.Name, Owners = area.Owners.Select(DisplayName).ToList(),
                PlayerOwned = area.PlayerOwned, PublicAccess = area.PublicAccess });
        }
        foreach (string zone in unmatchedZones.Keys) result.TryAdd(zone, new PropertyRule { Name = zone });
        foreach (string zone in preservedZones) result.TryAdd(zone, new PropertyRule { Name = zone });
        foreach (var rule in PropertyStore.AllRules) result[rule.Name] = rule;
        var snapshot = result.Values.Select(r =>
        {
            var effective = global ? GlobalProperties.Index.Match(r.Name) : PropertyStore.Match(r.Name);
            // Never present a save-only grant as a global default.
            if (global && effective == null && PropertyStore.Index.Match(r.Name) != null) return new PropertyRule { Name = r.Name };
            return effective == null ? r : new PropertyRule { Name = r.Name, Owners = effective.Owners.ToList(),
                PlayerOwned = effective.PlayerOwned, PublicAccess = effective.PublicAccess };
        }).OrderBy(r => r.Name).ToArray();
        if (global) globalProperties = snapshot; else knownProperties = snapshot;
        return snapshot;
    }

    internal static string PropertyNameAt(Vector2Int position)
    {
        Refresh();
        return Ready && tiles.TryGetValue(position, out var area) ? area.Name : MapZone.GetPositionZoneName(position);
    }

    internal static string PropertyStatus(string name)
    {
        Refresh();
        if (!Ready) return "";
        if (preservedZones.Contains(PropertyNames.Normalize(name)))
            return "Vanilla property: the game's existing ownership and behavior are preserved. Use Apply property settings or Transfer + rename tiles only to deliberately override them.";
        return unmatchedZones.TryGetValue(PropertyNames.Normalize(name), out var reason) ? reason : "";
    }

    internal static string Rescan()
    {
        if (!Plugin.EnabledSetting.Value || WorldInfoManager.Instance == null || Player.Instance == null || SerializationManager.loadingSave)
            return Summary();
        var registry = (Dictionary<Vector2Int, MapZone>)Registered.GetValue(null)!;
        int recovered = 0;
        // Inspector edits can give an initially unnamed MapZone a label without
        // calling SetZoneName. Only this explicit rescan searches the whole scene.
        foreach (var zone in UnityEngine.Object.FindObjectsOfType<MapZone>())
        {
            if (zone == null || !zone.gameObject.activeInHierarchy || string.IsNullOrWhiteSpace(zone.zoneName) || zone.zoneName == "Outside") continue;
            var position = zone.transform.GetVector2IntPosition();
            if (registry.TryGetValue(position, out var registered) && registered != null && registered.gameObject.activeInHierarchy) continue;
            zone.SetZoneName(zone.zoneName);
            recovered++;
        }
        Dirty = discoverItems = true;
        Refresh();
        string diagnostic = $"Scanned {scannedTileCount} named tiles; recovered {recovered} unregistered zone(s); {unmatchedZones.Count} unassigned zone name(s); {preservedZones.Count} vanilla zone name(s) preserved.";
        lastRescan = diagnostic;
        Plugin.Log.LogInfo(diagnostic);
        foreach (var zone in unmatchedZones) Plugin.Log.LogInfo($"Unassigned zone '{zone.Key}': {zone.Value}");
        return Summary();
    }

    internal static string TransferProperty(string propertyName, string recipient, bool toPlayer)
    {
        if (!Plugin.EnabledSetting.Value) throw new InvalidOperationException("Enable named NPC property before transferring ownership.");
        if (WorldInfoManager.Instance == null || Player.Instance == null || SerializationManager.loadingSave)
            throw new InvalidOperationException("Load a world before transferring property.");
        string source = PropertyNames.Normalize(propertyName);
        string target = PropertyNames.Normalize(toPlayer ? Player.Instance.playerName : recipient);
        if (target.Length == 0) throw new ArgumentException("The new owner needs a name.");
        if (!toPlayer && NeuralNPC.neuralNPCs.Values.Count(n => n != null && n.npcName != NPCName.None &&
            (!n.IsCustomNPC() || n.GetComponent<CustomNPCHandler>() != null) &&
            string.Equals(PropertyNames.Normalize(n.GetFinalName()), target, StringComparison.OrdinalIgnoreCase)) != 1)
            throw new ArgumentException("Select one loaded NPC with a unique full name.");
        if (source.Length == 0) throw new ArgumentException("Select a property to transfer.");
        var registry = (Dictionary<Vector2Int, MapZone>)Registered.GetValue(null)!;
        var moving = registry.Values.Where(z => z != null && z.gameObject.activeInHierarchy)
            .Select(z => (zone: z, name: z.zoneName, label: PropertyNames.Normalize(z.zoneName)))
            .Where(z => PropertyNames.BelongsTo(z.label, source)).ToArray();
        if (moving.Length == 0) throw new ArgumentException("No loaded tiles match that property name.");
        var knownOwners = NeuralNPC.neuralNPCs.Values.Where(n => n != null &&
                (!n.IsCustomNPC() || n.GetComponent<CustomNPCHandler>() != null)).Select(n => n.GetFinalName())
            .Concat(PropertyStore.AllRules.SelectMany(r => r.Owners)).Append(Player.Instance.playerName);
        string destination = PropertyNames.RenameForOwner(source, target, knownOwners);
        bool Conflict(string name) => !PropertyNames.BelongsTo(name, source) && PropertyNames.BelongsTo(name, destination);
        if (!destination.Equals(source, StringComparison.OrdinalIgnoreCase) &&
            (registry.Values.Any(z => z != null && z.gameObject.activeInHierarchy && Conflict(PropertyNames.Normalize(z.zoneName))) ||
             PropertyStore.AllRules.Any(r => Conflict(r.Name))))
            throw new InvalidOperationException("The new property name is already used. Give this property a distinct name first.");

        // Prepare and validate the entire replacement before changing any tile.
        // Policy boundaries come from the rules, including rooms with no loaded
        // floor of their own. Only effective differences need a new local rule.
        var newOwners = toPlayer ? Array.Empty<string>() : new[] { target };
        var next = PropertyStore.Rules.Where(r => !PropertyNames.BelongsTo(r.Name, source)).ToList();
        var sourceAccess = PropertyStore.Match(source)?.PublicAccess ?? false;
        next.Add(PropertyRule.Create(destination, newOwners, toPlayer, sourceAccess));
        var boundaries = PropertyStore.AllRules.Select(r => r.Name)
            .Where(name => name.Length > source.Length && PropertyNames.BelongsTo(name, source))
            .Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (string name in boundaries)
        {
            int separator = name.LastIndexOf(" - ", StringComparison.Ordinal);
            string parent = separator <= source.Length ? source : name.Substring(0, separator);
            bool isPublic = PropertyStore.Match(name)?.PublicAccess ?? false;
            if ((PropertyStore.Match(parent)?.PublicAccess ?? false) == isPublic) continue;
            next.Add(PropertyRule.Create(destination + name.Substring(source.Length), newOwners, toPlayer, isPublic));
        }
        var replacement = new PropertyRuleIndex(next);
        int changed = 0;
        try
        {
            foreach (var entry in moving)
            {
                changed++;
                entry.zone.SetZoneName(destination + entry.label.Substring(source.Length));
            }
            PropertyStore.Replace(replacement);
        }
        catch
        {
            for (int i = changed - 1; i >= 0; i--)
            {
                var entry = moving[i];
                if (entry.zone == null || entry.zone.zoneName == entry.name) continue;
                try { entry.zone.SetZoneName(entry.name); }
                catch (Exception ex) { Plugin.Log.LogWarning("Could not restore a transferred tile: " + ex.Message); }
            }
            Dirty = true;
            Refresh();
            throw;
        }
        Dirty = true;
        Refresh();
        return destination;
    }

    private static readonly Vector2Int[] directions = { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };

    private static void RebuildBuildingComponents()
    {
        buildingComponents.Clear();
        int component = 0;
        var pending = new Queue<Vector2Int>();
        foreach (var entry in tiles)
        {
            if (buildingComponents.ContainsKey(entry.Key)) continue;
            component++;
            buildingComponents[entry.Key] = component;
            pending.Enqueue(entry.Key);
            while (pending.Count > 0)
            {
                var p = pending.Dequeue();
                foreach (var direction in directions)
                {
                    var neighbor = new Vector2Int(p.x + direction.x, p.y + direction.y);
                    if (tiles.TryGetValue(neighbor, out var area) && string.Equals(area.Building, entry.Value.Building, StringComparison.OrdinalIgnoreCase) &&
                        buildingComponents.TryAdd(neighbor, component)) pending.Enqueue(neighbor);
                }
            }
        }
    }

    internal static string? BuildingAt(Vector2Int position)
    {
        Refresh();
        return Ready && tiles.TryGetValue(position, out var area) ? area.Building : null;
    }

    internal static bool OnResponseRoute(Vector2Int entrance, string building, Vector2Int here, Vector2Int door)
    {
        return string.Equals(BuildingAt(entrance), building, StringComparison.OrdinalIgnoreCase) &&
            buildingComponents.TryGetValue(entrance, out int component) &&
            buildingComponents.TryGetValue(here, out int occupant) && occupant == component &&
            buildingComponents.TryGetValue(door, out int next) && next == component;
    }

    internal static List<NeuralNPC> LocalDoorOccupants(Door door, int range)
    {
        var occupants = new List<NeuralNPC>();
        var position = door.transform.GetVector2IntPosition();
        Refresh();
        if (!Ready || !buildingComponents.TryGetValue(position, out int component)) return occupants;
        foreach (var npc in NeuralNPC.neuralNPCs.Values)
        {
            if (npc == null || npc.npcName == NPCName.None || !npc.gameObject.activeInHierarchy ||
                (npc.IsCustomNPC() && npc.GetComponent<CustomNPCHandler>() == null)) continue;
            var here = npc.transform.GetVector2IntPosition();
            if (Math.Abs((long)here.x - position.x) + Math.Abs((long)here.y - position.y) <= range &&
                buildingComponents.TryGetValue(here, out int npcComponent) && npcComponent == component) occupants.Add(npc);
        }
        return occupants;
    }

    internal static string Summary()
    {
        Refresh();
        if (!Plugin.EnabledSetting.Value) return "Named property ownership is disabled.";
        if (WorldInfoManager.Instance == null || Player.Instance == null) return "Load a world to see its named properties.";
        if (SerializationManager.loadingSave) return "The world is loading.";
        string scanSummary = lastRescan.Length > 0 ? lastRescan + "\n\n" : "";
        if (tiles.Count == 0) return scanSummary + "No assigned properties found. Use Property names and owners to inspect detected zone names and assign an owner.";
        string playerSummary = playerTileCount > 0 ? $"Player: {playerTileCount} owned tiles. Full property access.\n\n" : "";
        var counts = new Dictionary<NPCName, (int doors, int beds)>();
        void Count(MonoBehaviour target, bool door)
        {
            if (target == null || !target.gameObject.activeInHierarchy ||
                !tiles.TryGetValue(target.transform.GetVector2IntPosition(), out var area)) return;
            foreach (var owner in area.Owners)
            {
                counts.TryGetValue(owner, out var n);
                counts[owner] = door ? (n.doors + 1, n.beds) : (n.doors, n.beds + 1);
            }
        }
        foreach (var door in Door.allDoors) Count(door, true);
        foreach (var bed in Bed.beds) Count(bed, false);
        return scanSummary + playerSummary + string.Join("\n\n", ownerPositions.Keys.OrderBy(DisplayName).Select(owner =>
        {
            counts.TryGetValue(owner, out var n);
            return $"{DisplayName(owner)}: {ownerPositions[owner].Count} tiles, {n.doors} doors, {n.beds} beds\nPlayer access: {(HasAccess(owner) ? "granted" : "key not yet shared")}";
        }));
    }

    private static string DisplayName(NPCName owner) => lastNames.TryGetValue(owner, out var name) && !string.IsNullOrWhiteSpace(name)
        ? name : owner.ToString();

    internal static bool HasAccess(NPCName owner)
    {
        if (!Ready || owner == NPCName.None) return false;
        if (WorldInfoManager.Instance.ownedPlots.Contains(owner)) return true;
        if (NeuralNPC.neuralNPCs.TryGetValue(owner, out var npc) && npc != null && npc.givenKeys) return true;
        var inventory = Player.Instance.worldInventory?.inventory;
        if (inventory != null)
            foreach (var item in inventory.items)
                if (item != null && item.TryGetItemComponent<ItemComponent_Key>(out var key) && key.target == owner) return true;
        return false;
    }

    internal static bool HasAccess(NPCName[] owners)
    {
        foreach (var owner in owners) if (HasAccess(owner)) return true;
        return false;
    }

    internal static void SyncObject(MonoBehaviour target)
    {
        if (target == null) return;
        Refresh();
        if (Ready) ApplyOwnership(target, null);
    }

    private static void ApplyOwnership(MonoBehaviour target, HashSet<NPCName>? access)
    {
        if (target == null) return;
        if (!target.gameObject.activeInHierarchy || !tiles.TryGetValue(target.transform.GetVector2IntPosition(), out var area))
        {
            Forget(target);
            return;
        }
        if (!originals.TryGetValue(target, out var original)) originals.Add(target, original = new OwnershipSnapshot(target));
        var owners = area.Owners;
        switch (target)
        {
            case Door door:
                if (door.owners == null || door.owners.Count != owners.Length || !SameOwners(door.owners, owners))
                    door.owners = new List<NPCName>(owners);
                if (area.PublicAccess) door.isLocked = false;
                break;
            case Bed bed:
                // Keep a valid native owner. Every co-owner retains tile access.
                if (Array.IndexOf(owners, bed.owner) < 0) bed.owner = owners.Length > 0 ? owners[0] : NPCName.None;
                break;
            case Pickupable furniture: furniture.owned = !Allowed(area, access); break;
            case WorldItem item:
                // A dropped item must never become owned when a key is removed.
                item.owned = original.Owned && !Allowed(area, access);
                break;
        }
    }

    private static bool SameOwners(List<NPCName> current, NPCName[] owners)
    {
        for (int i = 0; i < owners.Length; i++) if (current[i] != owners[i]) return false;
        return true;
    }

    private static bool Allowed(Area area, HashSet<NPCName>? access)
    {
        if (area.PlayerOwned) return true;
        if (access == null) return HasAccess(area.Owners);
        foreach (var owner in area.Owners) if (access.Contains(owner)) return true;
        return false;
    }

    // WorldItem has no native all-items list. Track spawns cheaply and discover
    // existing items on newly managed land, including after loading or re-enabling.
    internal static void TrackItem(WorldItem item)
    {
        if (Plugin.EnabledSetting.Value && item != null) worldItems.Add(item);
    }

    private static void DiscoverItems(IEnumerable<Vector2Int> positions)
    {
        foreach (var position in positions)
        {
            if (!Turfs.TryGetTurfGameObjects(position, out var objects)) continue;
            foreach (var go in objects)
                if (go != null && go.TryGetComponent<WorldItem>(out var item)) TrackItem(item);
        }
    }

    private static void SyncAllObjects()
    {
        foreach (var target in originals.Keys) if (target == null) destroyed.Add(target!);
        foreach (var target in destroyed) originals.Remove(target);
        destroyed.Clear();
        worldItems.RemoveWhere(item => item == null);
        if (tiles.Count == 0 && originals.Count == 0) return;
        // Access is cached only for this synchronous pass. Gameplay queries see
        // inventory changes immediately, even if the next refresh isn't due yet.
        batchAccess.Clear();
        foreach (var owner in ownerPositions.Keys)
            if (world!.ownedPlots.Contains(owner)) batchAccess.Add(owner);
        var inventory = Player.Instance.worldInventory?.inventory;
        if (inventory != null && batchAccess.Count != ownerPositions.Count)
            foreach (var item in inventory.items)
                if (item != null && item.TryGetItemComponent<ItemComponent_Key>(out var key)) batchAccess.Add(key.target);
        foreach (var door in Door.allDoors) ApplyOwnership(door, batchAccess);
        foreach (var bed in Bed.beds) ApplyOwnership(bed, batchAccess);
        foreach (var furniture in Pickupable.allPickupables) ApplyOwnership(furniture, batchAccess);
        foreach (var item in worldItems) ApplyOwnership(item, batchAccess);
    }

    // A value snapshot avoids a closure and delegate for every managed object
    // and every save. A default snapshot is a no-op for unmanaged objects.
    internal readonly struct OwnershipSnapshot
    {
        private readonly MonoBehaviour? target;
        private readonly List<NPCName>? owners;
        private readonly NPCName owner;
        internal readonly bool Owned;

        internal OwnershipSnapshot(MonoBehaviour target)
        {
            this.target = target;
            owners = (target as Door)?.owners;
            owner = target is Bed bed ? bed.owner : NPCName.None;
            Owned = target is Pickupable furniture ? furniture.owned : target is WorldItem item && item.owned;
        }

        internal void Restore()
        {
            if (target == null) return;
            switch (target)
            {
                case Door door: door.owners = owners!; break;
                case Bed bed: bed.owner = owner; break;
                case Pickupable furniture: furniture.owned = Owned; break;
                case WorldItem item: item.owned = Owned; break;
            }
        }
    }

    internal static OwnershipSnapshot BeforeSerialize(MonoBehaviour target)
    {
        if (!originals.TryGetValue(target, out var original)) return default;
        var reapply = new OwnershipSnapshot(target);
        original.Restore();
        return reapply;
    }

    internal static void Forget(MonoBehaviour target)
    {
        if (originals.Remove(target, out var original)) original.Restore();
    }

    internal static HashSet<Vector2Int> GetPositions(NPCName owner)
    {
        Refresh();
        if (!Ready) return new HashSet<Vector2Int>();
        var result = ownerPositions.TryGetValue(owner, out var owned) ? new HashSet<Vector2Int>(owned) : new HashSet<Vector2Int>();
        foreach (var plot in Plot.allPlots)
        {
            if (plot == null || generatedPlots.Contains(plot) || plot.owners == null || !plot.owners.Contains(owner)) continue;
            for (int y = plot.bounds.yMin; y < plot.bounds.yMax; y++)
                for (int x = plot.bounds.xMin; x < plot.bounds.xMax; x++)
                {
                    var position = new Vector2Int(x, y);
                    if (!tiles.ContainsKey(position)) result.Add(position);
                }
        }
        return result;
    }

    internal static List<GameObject> FindObjects(NPCName owner, Predicate<GameObject> predicate) =>
        FindObjects(GetPositions(owner), predicate);

    private static List<GameObject> FindObjects(HashSet<Vector2Int> positions, Predicate<GameObject> predicate)
    {
        var result = new List<GameObject>();
        var seen = new HashSet<GameObject>();
        foreach (var p in positions)
        {
            if (!Turfs.TryGetTurfGameObjects(p, out var objects)) continue;
            foreach (var go in objects)
                if (go != null && go.activeInHierarchy && predicate(go) && seen.Add(go)) result.Add(go);
        }
        return result;
    }

    internal static Vector2Int FindPosition(NPCName owner, Predicate<GameObject> predicate)
    {
        var all = GetPositions(owner);
        var objects = FindObjects(all, g => predicate(g) && !Turfs.IsOccupiedByCharacter(g.transform.GetVector2IntPosition()));
        if (objects.Count > 0) return objects[UnityEngine.Random.Range(0, objects.Count)].transform.GetVector2IntPosition();
        var positions = all.Where(p => Turfs.IsValidTurf(p) && !TurfCollider.HasImpassableCollider(p) && !Turfs.IsOccupiedByCharacter(p)).ToList();
        if (positions.Count == 0) positions.AddRange(all);
        // No property remains after a full transfer: keep the caller at their current
        // position instead of selecting a former home or indexing an empty list.
        if (positions.Count == 0) return NeuralNPC.neuralNPCs.TryGetValue(owner, out var npc) && npc != null
            ? npc.transform.GetVector2IntPosition() : Player.Instance.transform.GetVector2IntPosition();
        return positions[UnityEngine.Random.Range(0, positions.Count)];
    }

    internal static void UnlockObjects(NPCName owner)
    {
        foreach (var position in GetPositions(owner))
        {
            if (!Turfs.TryGetTurfGameObjects(position, out var objects)) continue;
            foreach (var go in objects)
            {
                if (go == null || !go.activeInHierarchy) continue;
                foreach (var component in go.GetComponents<IPlotUnlockable>())
                {
                    if (tiles.ContainsKey(position))
                    {
                        // The single batch below applies derived permissions without
                        // baking PlotUnlock into a managed object's original state.
                        if (component is WorldItem item) { TrackItem(item); continue; }
                        if (component is Pickupable) continue;
                    }
                    component.PlotUnlock();
                }
            }
        }
        // Some newly spawned furniture may not yet have registered with Turfs.
        SyncAllObjects();
    }

    internal static void OnNewDay(int day)
    {
        // Extend eligibility through the normal event. No NPCFunction, NeuralNPC,
        // Confrontation, or NPCRoutine implementation is patched or replaced.
        if (!Ready || !Plugin.CustomKeyOffers.Value || WalkUpManager.Instance == null) return;
        Dirty = true;
        Refresh();
        foreach (var npc in NeuralNPC.neuralNPCs.Values)
        {
            if (npc == null || !npc.IsCustomNPC() || npc.relationshipLevel < 80 || npc.givenKeys || !ownerPositions.ContainsKey(npc.npcName)) continue;
            if (WalkUpManager.Instance.HasConfrontation(npc.npcName)) continue;
            var executor = npc.GetComponent<NPCRoutineExecutor>();
            if (executor != null && executor.GetCurrentAndPreOverrideRoutines().Any(r =>
                r.GetRoutineArgument<RoutineArgument_SeekPlayerAndTalk>() is { } seek &&
                ActiveConfrontation.GetValue(seek) is Confrontation_GiveKeys)) continue;
            WalkUpManager.Instance.AddConfrontation(npc.npcName, new Confrontation_GiveKeys());
            Plugin.Log.LogInfo($"Queued the native house-key offer for {npc.GetFinalName()}.");
        }
    }
}
