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
        internal readonly string Name, Zone;
        internal readonly NPCName[] Owners;
        internal readonly bool PlayerOwned, PublicAccess;
        internal Area(string name, string zone, NPCName[] owners, bool playerOwned, bool publicAccess = false)
        { Name = name; Zone = zone; Owners = owners; PlayerOwned = playerOwned; PublicAccess = publicAccess; }
        internal bool SameAs(Area other) => Name == other.Name && Zone == other.Zone &&
            PlayerOwned == other.PlayerOwned && PublicAccess == other.PublicAccess && Owners.SequenceEqual(other.Owners);
    }
    private static readonly FieldInfo Registered = AccessTools.Field(typeof(MapZone), "registered");
    private static readonly FieldInfo ActiveConfrontation = AccessTools.Field(typeof(RoutineArgument_SeekPlayerAndTalk), "confrontation");
    private static Dictionary<Vector2Int, Area> tiles = new();
    private static readonly Dictionary<Vector2Int, int> zoneComponents = new();
    private static readonly Dictionary<MonoBehaviour, Action> originals = new();
    private static readonly List<Plot> generatedPlots = new();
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

    internal static void Reset()
    {
        foreach (var item in originals.ToArray())
            if (item.Key != null) item.Value();
        originals.Clear();
        RemovePlots();
        tiles.Clear();
        zoneComponents.Clear();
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
        foreach (var plot in generatedPlots) Plot.allPlots.Remove(plot);
        generatedPlots.Clear();
        if (plotRoot != null) UnityEngine.Object.Destroy(plotRoot);
        plotRoot = null;
    }

    internal static void AfterLoad()
    {
        GlobalProperties.ReloadSafely();
        Dirty = true;
        Refresh();
    }

    internal static void Refresh()
    {
        if (refreshing || !Plugin.EnabledSetting.Value || SerializationManager.loadingSave) return;
        if (WorldInfoManager.Instance == null || Player.Instance == null) return;
        if (world != WorldInfoManager.Instance)
        {
            Reset();
            world = WorldInfoManager.Instance;
        }
        if (!Dirty && Time.unscaledTime < nextRefresh) return;
        refreshing = true;
        Dirty = false;
        nextRefresh = Time.unscaledTime + 2f;
        try
        {
            var names = new PropertyNames();
            var npcNames = new PropertyNames();
            names.Add(Player.Instance.playerName, PlayerNameToken);
            foreach (var npc in NeuralNPC.neuralNPCs.Values)
            {
                if (npc == null || npc.npcName == NPCName.None) continue;
                // A custom NPC can be registered before its content handler has finished initializing.
                if (npc.IsCustomNPC() && npc.GetComponent<CustomNPCHandler>() == null) continue;
                names.Add(npc.GetFinalName(), (int)npc.npcName);
                npcNames.Add(npc.GetFinalName(), (int)npc.npcName);
            }
            var resolved = new Dictionary<string, Area?>(StringComparer.Ordinal);
            var next = new Dictionary<Vector2Int, Area>();
            var registry = (Dictionary<Vector2Int, MapZone>)Registered.GetValue(null)!;
            unmatchedZones.Clear();
            preservedZones.Clear();
            scannedTileCount = 0;
            foreach (var entry in registry)
            {
                if (entry.Value == null || !entry.Value.gameObject.activeInHierarchy) continue;
                string label = entry.Value.zoneName ?? "";
                if (string.IsNullOrWhiteSpace(label) || label == "Outside") continue;
                scannedTileCount++;
                if (!resolved.TryGetValue(label, out var area))
                {
                    PropertyRule? rule = PropertyStore.Match(label);
                    if (rule != null)
                    {
                        var owners = rule.Owners.Select(n => npcNames.TryFindNPC(n, out int id) ? (NPCName?)id : null)
                            .Where(n => n.HasValue).Select(n => n!.Value).Distinct().OrderBy(n => (int)n).ToArray();
                        // Keep explicit transfers authoritative even when an NPC owner is absent.
                        area = new Area(PropertyNames.Normalize(rule.Name), PropertyNames.Normalize(label), owners, rule.PlayerOwned, rule.PublicAccess);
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
                            PropertyNames.Normalize(label), playerOwned ? Array.Empty<NPCName>() : new[] { (NPCName)id }, playerOwned) : null;
                        if (ambiguous && warnedNames.Add(label))
                            Plugin.Log.LogWarning($"Skipped ambiguous property '{label}': more than one NPC matches. Use a unique full NPC name.");
                        if (!matched) unmatchedZones[PropertyNames.Normalize(label)] = ambiguous
                            ? "More than one character matches this name; assign owners explicitly."
                            : "No loaded NPC or player name matches; select an owner and apply a mapping.";
                    }
                    resolved[label] = area;
                }
                if (area != null) next[entry.Key] = area;
            }
            bool changed = next.Count != tiles.Count || next.Any(kv => !tiles.TryGetValue(kv.Key, out var old) || !old.SameAs(kv.Value));
            tiles = next;
            if (changed)
            {
                RebuildPlots();
                RebuildZoneComponents();
                Plugin.Log.LogInfo($"Named property: {tiles.Count} tiles, {tiles.Values.SelectMany(n => n.Owners).Distinct().Count()} NPC owner(s), {tiles.Values.Count(a => a.PlayerOwned)} player-owned tiles.");
            }
            // Recover access for properties named after the NPC already gave their key.
            foreach (NPCName owner in tiles.Values.SelectMany(n => n.Owners).Distinct())
                if (NeuralNPC.neuralNPCs.TryGetValue(owner, out var npc) && npc != null && npc.givenKeys)
                    world.ownedPlots.Add(owner);
            SyncAllObjects();
        }
        catch (Exception ex)
        {
            Plugin.Log.LogError("Could not refresh named NPC property: " + ex);
        }
        finally { refreshing = false; }
    }

    private static void RebuildPlots()
    {
        RemovePlots();
        if (tiles.Count == 0) return;
        plotRoot = new GameObject("NamedNPCProperty.RuntimePlots") { hideFlags = HideFlags.DontSave };
        plotRoot.transform.SetParent(world!.transform, false);
        // Compact boxes share the same owner set and player access. Room names
        // remain in the tile data used for local knocks and property transfers.
        foreach (var group in tiles.GroupBy(kv => (owners: string.Join("_", kv.Value.Owners.Select(n => (int)n)), player: kv.Value.PlayerOwned)))
        {
            foreach (var bounds in PropertyRectangles.Build(group.Select(kv => kv.Key)))
            {
                var go = new GameObject($"Property.{group.Key.owners}.{bounds.xMin}.{bounds.yMin}");
                go.transform.SetParent(plotRoot.transform, false);
                var plot = go.AddComponent<Plot>();
                // NPCName.None is the native shed owner; do not grant the entire shed when
                // the player receives some other property. Player rights use the tile query.
                plot.owners = group.First().Value.Owners.ToList();
                plot.bounds = bounds;
                generatedPlots.Add(plot);
            }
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
        if (!Plugin.EnabledSetting.Value || SerializationManager.loadingSave || !tiles.TryGetValue(position, out var found)) return false;
        owners = found.Owners;
        return true;
    }

    internal static bool HasProperty(NPCName owner)
    {
        Refresh();
        return Plugin.EnabledSetting.Value && !SerializationManager.loadingSave && tiles.Values.Any(a => a.Owners.Contains(owner));
    }

    internal static bool HasPropertyOverrides(NPCName owner)
    {
        Refresh();
        if (!Plugin.EnabledSetting.Value || SerializationManager.loadingSave) return false;
        if (tiles.Values.Any(a => a.Owners.Contains(owner))) return true;
        // A former owner's native plot can still overlap transferred tiles even when
        // they no longer own any named property. Filter those native searches too.
        return Plot.allPlots.Any(p => p != null && !generatedPlots.Contains(p) && p.owners != null &&
            p.owners.Contains(owner) && tiles.Keys.Any(v => p.bounds.Contains(new Vector3Int(v.x, v.y, 0))));
    }

    internal static bool PlayerOwns(Vector2Int position)
    {
        Refresh();
        return Plugin.EnabledSetting.Value && !SerializationManager.loadingSave && tiles.TryGetValue(position, out var area) && area.PlayerOwned;
    }

    internal static bool CanPlayerAccess(Vector2Int position) => TryOwners(position, out var owners) &&
        (PlayerOwns(position) || HasAccess(owners));

    // Public entry is separate from permission to build, sleep, or take furniture.
    internal static bool IsPublic(Vector2Int position)
    {
        Refresh();
        return Plugin.EnabledSetting.Value && !SerializationManager.loadingSave &&
            tiles.TryGetValue(position, out var area) && area.PublicAccess;
    }

    internal static IReadOnlyList<PropertyRule> KnownProperties()
    {
        Refresh();
        var result = tiles.Values.GroupBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new PropertyRule { Name = g.Key, Owners = g.First().Owners.Select(DisplayName).ToList(), PlayerOwned = g.First().PlayerOwned, PublicAccess = g.First().PublicAccess })
            .ToDictionary(r => r.Name, StringComparer.OrdinalIgnoreCase);
        // Unmatched zones must remain selectable so the player can diagnose a name
        // mismatch or assign explicit owners instead of seeing a missing property.
        foreach (string zone in unmatchedZones.Keys)
            if (!result.ContainsKey(zone)) result[zone] = new PropertyRule { Name = zone };
        foreach (string zone in preservedZones)
            if (!result.ContainsKey(zone)) result[zone] = new PropertyRule { Name = zone };
        foreach (var rule in PropertyStore.AllRules) result[rule.Name] = rule;
        return result.Values.Select(r => PropertyStore.Match(r.Name) is { } effective
            ? new PropertyRule { Name = r.Name, Owners = effective.Owners.ToList(), PlayerOwned = effective.PlayerOwned, PublicAccess = effective.PublicAccess } : r)
            .OrderBy(r => r.Name).ToArray();
    }

    internal static string PropertyNameAt(Vector2Int position)
    {
        Refresh();
        return tiles.TryGetValue(position, out var area) ? area.Name : MapZone.GetPositionZoneName(position);
    }

    internal static string PropertyStatus(string name)
    {
        Refresh();
        if (preservedZones.Contains(PropertyNames.Normalize(name)))
            return "Vanilla property: the game's existing ownership and behavior are preserved. Apply owners or Transfer + rename tiles only to deliberately override them.";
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
        Dirty = true;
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
        bool Belongs(string label, string root) => PropertyNames.Normalize(label).Equals(root, StringComparison.OrdinalIgnoreCase) ||
            PropertyNames.Normalize(label).StartsWith(root + " - ", StringComparison.OrdinalIgnoreCase);
        var registry = (Dictionary<Vector2Int, MapZone>)Registered.GetValue(null)!;
        var moving = registry.Values.Where(z => z != null && z.gameObject.activeInHierarchy && Belongs(z.zoneName, source)).Distinct()
            .Select(z => (zone: z, name: z.zoneName)).ToArray();
        if (source.Length == 0 || moving.Length == 0) throw new ArgumentException("No loaded tiles match that property name.");
        var knownOwners = NeuralNPC.neuralNPCs.Values.Where(n => n != null).Select(n => n.GetFinalName())
            .Concat(PropertyStore.AllRules.SelectMany(r => r.Owners)).Append(Player.Instance.playerName);
        string destination = PropertyNames.RenameForOwner(source, target, knownOwners);
        if (!destination.Equals(source, StringComparison.OrdinalIgnoreCase) &&
            (registry.Values.Any(z => z != null && z.gameObject.activeInHierarchy && !Belongs(z.zoneName, source) && Belongs(z.zoneName, destination)) ||
             PropertyStore.AllRules.Any(r => !Belongs(r.Name, source) && Belongs(r.Name, destination))))
            throw new InvalidOperationException("The new property name is already used. Give this property a distinct name first.");
        var beforeRules = PropertyStore.Rules.ToArray();
        bool publicAccess = PropertyStore.Match(source)?.PublicAccess ?? false;
        var roomAccess = moving.Select(entry => PropertyNames.Normalize(entry.name)).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name.Length).Select(name => (name, isPublic: PropertyStore.Match(name)?.PublicAccess ?? false)).ToArray();
        var newOwners = toPlayer ? Array.Empty<string>() : new[] { target };
        try
        {
            foreach (var entry in moving)
            {
                string oldName = PropertyNames.Normalize(entry.name);
                entry.zone.SetZoneName(destination + oldName.Substring(source.Length));
            }
            PropertyStore.SaveRule(destination, newOwners, source,
                playerOwned: toPlayer, transferSubareas: true, publicAccess: publicAccess, refresh: false);
            // Transfer every room's ownership, preserving its public/private door policy.
            // Apply all exceptions before refreshing so a private door never briefly
            // inherits its public parent's policy and loses its existing lock.
            foreach (var room in roomAccess)
            {
                string renamedRoom = destination + room.name.Substring(source.Length);
                if ((PropertyStore.Match(renamedRoom)?.PublicAccess ?? false) != room.isPublic)
                    PropertyStore.SaveRule(renamedRoom, newOwners, playerOwned: toPlayer, publicAccess: room.isPublic, refresh: false);
            }
        }
        catch
        {
            foreach (var entry in moving) if (entry.zone != null) entry.zone.SetZoneName(entry.name);
            PropertyStore.RestoreRules(beforeRules);
            Dirty = true;
            Refresh();
            throw;
        }
        Dirty = true;
        Refresh();
        return destination;
    }

    private static IEnumerable<Vector2Int> Neighbors(Vector2Int p)
    {
        yield return new Vector2Int(p.x + 1, p.y); yield return new Vector2Int(p.x - 1, p.y);
        yield return new Vector2Int(p.x, p.y + 1); yield return new Vector2Int(p.x, p.y - 1);
    }

    private static void RebuildZoneComponents()
    {
        zoneComponents.Clear();
        int component = 0;
        var pending = new Queue<Vector2Int>();
        foreach (var entry in tiles)
        {
            if (zoneComponents.ContainsKey(entry.Key)) continue;
            component++;
            zoneComponents[entry.Key] = component;
            pending.Enqueue(entry.Key);
            while (pending.Count > 0)
                foreach (var neighbor in Neighbors(pending.Dequeue()))
                    if (!zoneComponents.ContainsKey(neighbor) && tiles.TryGetValue(neighbor, out var area) &&
                        string.Equals(area.Zone, entry.Value.Zone, StringComparison.OrdinalIgnoreCase))
                    {
                        zoneComponents[neighbor] = component;
                        pending.Enqueue(neighbor);
                    }
        }
    }

    internal static List<NeuralNPC> LocalDoorOwners(Door door, int range)
    {
        var position = door.transform.GetVector2IntPosition();
        if (!TryOwners(position, out var owners) || !zoneComponents.TryGetValue(position, out int component)) return new List<NeuralNPC>();
        return NeuralNPC.neuralNPCs.Values.Where(n =>
        {
            if (n == null || !n.gameObject.activeInHierarchy || !owners.Contains(n.npcName)) return false;
            var here = n.transform.GetVector2IntPosition();
            return Math.Abs(here.x - position.x) + Math.Abs(here.y - position.y) <= range &&
                zoneComponents.TryGetValue(here, out int npcComponent) && npcComponent == component;
        }).ToList();
    }

    internal static string Summary()
    {
        Refresh();
        if (!Plugin.EnabledSetting.Value) return "Named property ownership is disabled.";
        if (WorldInfoManager.Instance == null || Player.Instance == null) return "Load a world to see its named properties.";
        if (SerializationManager.loadingSave) return "The world is loading.";
        string scanSummary = lastRescan.Length > 0 ? lastRescan + "\n\n" : "";
        if (tiles.Count == 0) return scanSummary + "No assigned properties found. Use Property names and owners to inspect detected zone names and assign an owner.";
        string playerSummary = tiles.Values.Any(a => a.PlayerOwned) ? $"Player: {tiles.Values.Count(a => a.PlayerOwned)} owned tiles. Full property access.\n\n" : "";
        return scanSummary + playerSummary + string.Join("\n\n", tiles.SelectMany(kv => kv.Value.Owners.Select(owner => (kv.Key, owner))).GroupBy(kv => kv.owner).OrderBy(g => DisplayName(g.Key)).Select(g =>
        {
            NPCName owner = g.Key;
            string name = DisplayName(owner);
            int doors = Door.allDoors.Count(d => d != null && tiles.TryGetValue(d.transform.GetVector2IntPosition(), out var a) && a.Owners.Contains(owner));
            int beds = Bed.beds.Count(b => b != null && tiles.TryGetValue(b.transform.GetVector2IntPosition(), out var a) && a.Owners.Contains(owner));
            return $"{name}: {g.Count()} tiles, {doors} doors, {beds} beds\nPlayer access: {(HasAccess(owner) ? "granted" : "key not yet shared")}";
        }));
    }

    private static string DisplayName(NPCName owner) => NeuralNPC.neuralNPCs.TryGetValue(owner, out var npc) && npc != null
        ? npc.GetFinalName() : owner.ToString();

    internal static bool HasAccess(NPCName owner)
    {
        if (WorldInfoManager.Instance == null || Player.Instance == null) return false;
        if (WorldInfoManager.Instance.ownedPlots.Contains(owner)) return true;
        if (NeuralNPC.neuralNPCs.TryGetValue(owner, out var npc) && npc != null && npc.givenKeys) return true;
        var inventory = Player.Instance.worldInventory?.inventory;
        return inventory != null && inventory.GetItemWithPredicate(i =>
            i.TryGetItemComponent<ItemComponent_Key>(out var key) && key.target == owner) != null;
    }

    internal static bool HasAccess(IEnumerable<NPCName> owners) => owners.Any(HasAccess);

    internal static void SyncObject(MonoBehaviour target)
    {
        if (target == null) return;
        Refresh();
        if (!Plugin.EnabledSetting.Value || SerializationManager.loadingSave) return;
        if (!tiles.TryGetValue(target.transform.GetVector2IntPosition(), out var area))
        {
            Forget(target);
            return;
        }
        if (!originals.ContainsKey(target)) originals.Add(target, Capture(target));
        var owners = area.Owners;
        bool access = area.PlayerOwned || HasAccess(owners);
        switch (target)
        {
            case Door door:
                if (door.owners == null || !door.owners.SequenceEqual(owners))
                    door.owners = owners.ToList();
                if (area.PublicAccess) door.isLocked = false;
                break;
            case Bed bed:
                // Native Bed has one owner slot. Preserve a current owner who belongs to the group;
                // tile ownership and key permissions recognize every co-owner.
                if (!owners.Contains(bed.owner)) bed.owner = owners.Length > 0 ? owners[0] : NPCName.None;
                break;
            case Pickupable furniture: furniture.owned = !access; break;
            case WorldItem item:
                // Loose items the player dropped retain their original unowned status.
                originals[target]();
                if (access) item.owned = false;
                break;
        }
    }

    private static void SyncAllObjects()
    {
        foreach (var target in originals.Keys.ToArray())
        {
            if (target == null) originals.Remove(target!);
            else SyncObject(target);
        }
        foreach (var door in Door.allDoors) SyncObject(door);
        foreach (var bed in Bed.beds) SyncObject(bed);
        foreach (var furniture in Pickupable.allPickupables) SyncObject(furniture);
        foreach (var position in tiles.Keys)
            foreach (var item in Turfs.GetTurfComponents<WorldItem>(position)) SyncObject(item);
    }

    private static Action Capture(MonoBehaviour target)
    {
        switch (target)
        {
            case Door door:
                var owners = door.owners;
                return () => { if (door != null) door.owners = owners; };
            case Bed bed:
                var owner = bed.owner;
                return () => { if (bed != null) bed.owner = owner; };
            case Pickupable furniture:
                bool furnitureOwned = furniture.owned;
                return () => { if (furniture != null) furniture.owned = furnitureOwned; };
            case WorldItem item:
                bool itemOwned = item.owned;
                return () => { if (item != null) item.owned = itemOwned; };
            default: return () => { };
        }
    }

    internal static Action? BeforeSerialize(MonoBehaviour target)
    {
        if (!originals.TryGetValue(target, out var restore)) return null;
        var reapply = Capture(target);
        restore();
        return reapply;
    }

    internal static void Forget(MonoBehaviour target)
    {
        if (!originals.TryGetValue(target, out var restore)) return;
        if (target != null) restore();
        originals.Remove(target!);
    }

    internal static HashSet<Vector2Int> GetPositions(NPCName owner)
    {
        Refresh();
        var result = new HashSet<Vector2Int>(tiles.Where(kv => kv.Value.Owners.Contains(owner)).Select(kv => kv.Key));
        foreach (var plot in Plot.allPlots)
        {
            if (plot == null || generatedPlots.Contains(plot) || plot.owners == null || !plot.owners.Contains(owner)) continue;
            for (int y = plot.bounds.yMin; y < plot.bounds.yMax; y++)
                for (int x = plot.bounds.xMin; x < plot.bounds.xMax; x++)
                {
                    var position = new Vector2Int(x, y);
                    if (!tiles.TryGetValue(position, out var area) || area.Owners.Contains(owner)) result.Add(position);
                }
        }
        return result;
    }

    internal static List<GameObject> FindObjects(NPCName owner, Predicate<GameObject> predicate) =>
        GetPositions(owner).SelectMany(Turfs.GetTurfGameObjects).Where(g => g != null && predicate(g)).Distinct().ToList();

    internal static Vector2Int FindPosition(NPCName owner, Predicate<GameObject> predicate)
    {
        var objects = FindObjects(owner, g => predicate(g) && !Turfs.IsOccupiedByCharacter(g.transform.GetVector2IntPosition()));
        if (objects.Count > 0) return objects[UnityEngine.Random.Range(0, objects.Count)].transform.GetVector2IntPosition();
        var positions = GetPositions(owner).Where(p => Turfs.IsValidTurf(p) && !TurfCollider.HasImpassableCollider(p) && !Turfs.IsOccupiedByCharacter(p)).ToList();
        if (positions.Count == 0) positions = GetPositions(owner).ToList();
        // No property remains after a full transfer: keep the caller at their current
        // position instead of selecting a former home or indexing an empty list.
        if (positions.Count == 0) return NeuralNPC.neuralNPCs.TryGetValue(owner, out var npc) && npc != null
            ? npc.transform.GetVector2IntPosition() : Player.Instance.transform.GetVector2IntPosition();
        return positions[UnityEngine.Random.Range(0, positions.Count)];
    }

    internal static void UnlockObjects(NPCName owner)
    {
        foreach (var position in GetPositions(owner))
            foreach (var go in Turfs.GetTurfGameObjects(position))
                foreach (var component in go.GetComponents<IPlotUnlockable>())
                {
                    if (component is MonoBehaviour target && (target is Pickupable || target is WorldItem) && tiles.ContainsKey(position)) SyncObject(target);
                    else component.PlotUnlock();
                }
        foreach (var target in originals.Keys.ToArray()) SyncObject(target);
    }

    internal static void OnNewDay(int day)
    {
        // Extend eligibility through the normal event. No NPCFunction, NeuralNPC,
        // Confrontation, or NPCRoutine implementation is patched or replaced.
        if (!Plugin.EnabledSetting.Value || !Plugin.CustomKeyOffers.Value || SerializationManager.loadingSave || WalkUpManager.Instance == null) return;
        Dirty = true;
        Refresh();
        foreach (var npc in NeuralNPC.neuralNPCs.Values)
        {
            if (npc == null || !npc.IsCustomNPC() || npc.relationshipLevel < 80 || npc.givenKeys || !tiles.Values.Any(a => a.Owners.Contains(npc.npcName))) continue;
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
