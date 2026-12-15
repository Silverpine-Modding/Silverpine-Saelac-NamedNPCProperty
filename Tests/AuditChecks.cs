using NamedNPCProperty;
using UnityEngine;

internal static class AuditChecks
{
    internal static void Run(Action<bool, string> check)
    {
        static bool Throws<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { return true; }
            return false;
        }
        static void Tick() { Time.unscaledTime += 3; PropertyController.Refresh(); }
        static T At<T>(int x) where T : MonoBehaviour, new()
        {
            var go = new GameObject();
            go.transform.position = new(x, 1200);
            if (!Turfs.Objects.TryGetValue(go.transform.position, out var list)) Turfs.Objects[go.transform.position] = list = new();
            list.Add(go);
            return go.AddComponent<T>();
        }
        PropertyController.Reset();
        PropertyStore.ForgetWorld();
        MapZone.Clear();
        WorldInfoManager.Instance = new GameObject().AddComponent<WorldInfoManager>();
        Player.Instance = new GameObject().AddComponent<Player>();
        var fish = NeuralNPC.neuralNPCs[NPCName.Custom3];
        fish.finalName = "Fish";
        fish.givenKeys = false;
        var directory = Path.Combine(Path.GetTempPath(), "NamedNPCProperty-audit-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(directory, "global-properties.json");
        try
        {
            GlobalProperties.Initialize(path);
            var names = new PropertyNames();
            names.Add("Night's Watch", 10);
            names.Add("Anne-Marie", 11);
            check(PropertyNames.Normalize(" \tFish’s\u00a0  House —\r\n Wing  ") == "Fish's House - Wing" &&
                PropertyNames.Normalize("\t \r\n") == "", "canonicalization handles Unicode whitespace and punctuation without trailing spaces");
            check(names.TryResolve("Night's Watch'S Hall - East", out var id, out _) && id == 10 &&
                names.TryResolve("Anne-Marie' Lodge", out id, out _) && id == 11, "separator lookup accepts internal and case-varied possessives");
            var zone = MapZone.Set(1200, 1200, "Fish's Abode");
            var door = At<Door>(1200);
            Door.allDoors.Add(door);
            door.owners.Add(NPCName.Orson);
            Tick();
            var first = PropertyController.KnownProperties();
            Turfs.Lookups = 0;
            Tick();
            check(ReferenceEquals(first, PropertyController.KnownProperties()) && door.owners.Single() == fish.npcName && Turfs.Lookups == 0,
                "unchanged periodic scans reuse the detected-property snapshot without searching turfs");
            zone.zoneName = "Unknown land";
            Tick();
            check(!PropertyController.TryOwners(new(1200, 1200), out _) && door.owners.Single() == NPCName.Orson &&
                PropertyController.KnownProperties().Any(r => r.Name == "Unknown land"), "direct inspector rename invalidates cached ownership even with an unchanged tile count");
            zone.zoneName = "Fish's Abode";
            Tick();
            fish.finalName = "Minnow";
            Tick();
            check(!PropertyController.HasProperty(fish.npcName) && !PropertyController.TryOwners(new(1200, 1200), out _),
                "renaming a custom NPC invalidates automatic labels with an unchanged roster size");
            fish.finalName = "Fish";
            Tick();
            var plot = Plot.allPlots.Single(p => p.bounds.Contains(new(1200, 1200, 0)));
            MapZone.Set(1300, 1200, "Other - Stable");
            Turfs.Lookups = 0;
            Tick();
            check(Plot.allPlots.Contains(plot) && Turfs.Lookups == 1, "adding a separate building retains the first plot and searches only the new tile for items");
            PropertyStore.SaveRule(zone.zoneName, new[] { "Fish" }, publicAccess: true);
            check(Plot.allPlots.Contains(plot) && PropertyController.IsPublic(new(1200, 1200)), "changing only door policy retains the registered plot");
            door.gameObject.SetActive(false);
            Tick();
            check(door.owners.Single() == NPCName.Orson, "inactive furniture and doors release derived ownership");
            door.gameObject.SetActive(true);
            Tick();
            check(door.owners.Single() == fish.npcName, "reactivated objects regain ownership without a zone rebuild");
            var item = At<WorldItem>(1200);
            item.owned = true;
            PropertyController.TrackItem(item);
            var key = new Item { key = new() { target = fish.npcName } };
            Player.Instance.worldInventory.inventory.items.Add(key);
            Pickupable.allPickupables.Add(At<Pickupable>(1200));
            Pickupable.allPickupables.Add(At<Pickupable>(1200));
            Item.Probes = 0;
            Tick();
            check(Item.Probes == 1, "a batch refresh inspects each inventory item once across multiple managed objects");
            check(!item.owned, "a newly spawned world item receives key access on an unchanged map");
            var snapshot = PropertyController.BeforeSerialize(item);
            check(item.owned, "serialization sees an owned world item's original flag");
            snapshot.Restore();
            check(!item.owned, "restoring a saved world item reapplies temporary key access");
            Player.Instance.worldInventory.inventory.items.Clear();
            check(!PropertyController.CanPlayerAccess(new(1200, 1200)), "key removal is visible to gameplay before the next scan");
            Tick();
            check(item.owned, "world item protection returns on key removal during a periodic scan");
            Player.Instance.worldInventory.inventory.items.Add(key);
            Tick();
            item.transform.position = new(1230, 1200);
            Tick();
            check(item.owned, "moving a tracked item outside a managed area restores its original ownership");
            GlobalProperties.SaveRule(zone.zoneName, new[] { "Other" });
            var global = PropertyController.KnownProperties(global: true).Single(r => r.Name == zone.zoneName);
            check(global.Owners.Single() == "Other" && !global.PublicAccess && PropertyController.KnownProperties().Single(r => r.Name == zone.zoneName).PublicAccess,
                "global and local list entries display their own owners and public status");
            PropertyStore.SaveRule("Second House", new[] { "Fish" });
            GlobalProperties.SaveRule("Second House", new[] { "Other" });
            string before = File.ReadAllText(path);
            check(Throws<InvalidOperationException>(() => GlobalProperties.SaveRule(" second HOUSE ", new[] { "Fish" }, zone.zoneName)) &&
                before == File.ReadAllText(path), "global rename collisions preserve the JSON file");
            var oldIndex = PropertyStore.Index;
            check(Throws<InvalidOperationException>(() => PropertyStore.SaveRule(" second HOUSE ", new[] { "Other" }, zone.zoneName)) &&
                ReferenceEquals(oldIndex, PropertyStore.Index), "save rename collisions preserve both mappings");
            check(Throws<InvalidDataException>(() => PropertyStore.SaveRule("Empty", new[] { "   " })) &&
                Throws<InvalidDataException>(() => PropertyStore.SaveRule("Oversized", Enumerable.Range(0, 1025).Select(n => "Owner " + n))) &&
                ReferenceEquals(oldIndex, PropertyStore.Index), "blank and oversized owner lists cannot make a save unreadable");
            check(Throws<InvalidDataException>(() => PropertyStore.RestoreRules(Enumerable.Range(0, 4097).Select(i => new PropertyRule { Name = "Home " + i }))) &&
                ReferenceEquals(oldIndex, PropertyStore.Index), "mapping count limits are enforced before replacing the active index");
            PropertyStore.SaveRule("Family Inn", new[] { "Fish" }, publicAccess: true);
            PropertyStore.SaveRule("Family Inn - Upstairs", new[] { "Fish" });
            PropertyStore.SaveRule("Family Inn - Upstairs - Library", new[] { "Fish" }, publicAccess: true);
            var hall = MapZone.Set(1201, 1200, "Family Inn - Upstairs - Hall");
            var lobby = MapZone.Set(1202, 1200, "Family Inn - Lobby");
            var bedroom = At<Door>(1201);
            bedroom.isLocked = true;
            Door.allDoors.Add(bedroom);
            lobby.BeforeRename = _ => throw new IOException("blocked");
            check(Throws<IOException>(() => PropertyController.TransferProperty("Family Inn", "Other", false)) &&
                hall.zoneName == "Family Inn - Upstairs - Hall" && PropertyStore.Index.Contains("Family Inn"),
                "a persistent tile rename failure rolls back earlier changes without retrying the rejected tile");
            lobby.BeforeRename = null;
            string moved = PropertyController.TransferProperty("Family Inn", "Other", false);
            MapZone.Set(1203, 1200, moved + " - Upstairs - New Room");
            MapZone.Set(1204, 1200, moved + " - Upstairs - Library - Annex");
            Tick();
            check(bedroom.isLocked && !PropertyController.IsPublic(new(1201, 1200)) && PropertyController.IsPublic(new(1202, 1200)) &&
                !PropertyController.IsPublic(new(1203, 1200)) && PropertyController.IsPublic(new(1204, 1200)),
                "transfer preserves private intermediate rooms and unloaded nested public exceptions for future tiles");
            Player.Instance.transform.position = new(1200, 1200);
            PropertyDoors.ShowKnockDialog(bedroom);
            var knock = DialogBox.Instance.Options.Single(o => o.Label == "Knock on the Door").Callback!;
            bedroom.isLocked = false;
            int sounds = AudioPlayer.Instance.Sounds.Count;
            knock();
            check(AudioPlayer.Instance.Sounds.Count == sounds, "a stale knock cannot summon a resident after the door unlocks");
            var player = Player.Instance;
            Player.Instance = null!;
            check(!PropertyController.TryOwners(new(1200, 1200), out _) && !PropertyController.IsPublic(new(1200, 1200)) &&
                !PropertyController.HasProperty(fish.npcName), "no cached permissions are exposed during player teardown");
            Player.Instance = player;
            WorldInfoManager.Instance = new GameObject().AddComponent<WorldInfoManager>();
            Tick();
            check(PropertyStore.Rules.Count == 0 && !PropertyController.IsPublic(new(1200, 1200)) &&
                door.owners.Single() == NPCName.Custom2, "a new world cannot inherit local settings even without a save-load callback");
            using var data = new MemoryStream();
            using (var writer = new BinaryWriter(data, System.Text.Encoding.UTF8, true)) PropertyRule.Write(writer, Array.Empty<PropertyRule>());
            var metadata = UnityEngine.Object.Instantiate(Silverpine.ModdingTools.SerializablePrefabs.Template);
            var registrar = metadata.GetComponent<TurfRegistrar>()!;
            var store = metadata.GetComponent<PropertyStore>()!;
            using var reader = new BinaryReader(data);
            data.Position = 0;
            store.Deserialize(reader);
            check(registrar.Unregisters == 0 && registrar.preventRegistration, "an unregistered metadata import does not perform a spurious turf removal");
            Turfs.Objects[metadata.transform.position] = new() { metadata };
            data.Position = 0;
            store.Deserialize(reader);
            check(registrar.Unregisters == 1 && registrar.preventRegistration && !Turfs.Objects[metadata.transform.position].Contains(metadata),
                "native load removes a registered metadata prefab from the turf exactly once");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (Directory.Exists(directory)) Directory.Delete(directory);
        }
    }
}
