using NamedNPCProperty;
using UnityEngine;

internal static class PublicPropertyChecks
{
    internal static void Run(Action<bool, string> check)
    {
        var originalRules = PropertyStore.Rules.ToArray();
        var originalAccess = WorldInfoManager.Instance.ownedPlots.ToArray();
        var npc = NeuralNPC.neuralNPCs[NPCName.Custom1];
        bool originalKeys = npc.givenKeys;
        var family = new[] { "Mara Vell", "Fish" };
        string directory = Path.Combine(Path.GetTempPath(), "NamedNPCProperty-public-tests-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(directory, "global-properties.json");
        try
        {
            GlobalProperties.Initialize(path);
            WorldInfoManager.Instance.ownedPlots.Clear(); npc.givenKeys = false;
            NeuralNPC.neuralNPCs[NPCName.Custom3].givenKeys = false;
            Player.Instance.worldInventory.inventory.items.Clear();
            var commonZone = MapZone.Set(900, 900, "Test Tavern - Common");
            var privateZone = MapZone.Set(901, 900, "Test Tavern - Bedroom");
            MapZone.Set(902, 900, "Test Tavern - Bedroom - Balcony");
            MapZone.Set(903, 900, "Test Tavern Annex");
            MapZone.Set(904, 900, "Gareth's Tavern - Common Room");
            var common = DoorAt(900); var bedroom = DoorAt(901); var balcony = DoorAt(902);
            var unrelated = DoorAt(903); var native = DoorAt(904);
            native.owners.Add(NPCName.Gareth);
            var bed = At<Bed>(900); Bed.beds.Add(bed);
            var furniture = At<Pickupable>(900); Pickupable.allPickupables.Add(furniture);
            PropertyStore.SaveRule("Test Tavern - Bedroom", family);
            PropertyStore.SaveRule("Test Tavern", family, publicAccess: true);
            PropertyStore.SaveRule("Test Tavern - Bedroom - Balcony", family, publicAccess: true);
            check(!common.isLocked && !balcony.isLocked && bedroom.isLocked && unrelated.isLocked && native.isLocked,
                "public settings unlock only matching doors, preserving private rooms and unrelated vanilla doors");
            check(common.owners.SequenceEqual(new[] { NPCName.Custom1, NPCName.Custom3 }) && bed.owner == NPCName.Custom1,
                "public properties retain shared NPC door and bed ownership");
            check(!PropertyController.CanPlayerAccess(new(900, 900)) && !PropertyController.PlayerOwns(new(900, 900)) && furniture.owned,
                "public entry does not grant building, bed, or furniture access");
            check(PropertyDoors.CanPlayerOpen(common) && !PropertyDoors.CanPlayerOpen(bedroom), "visitors can open public doors without gaining private-room access");
            check(!common.TryLock(npc.gameObject) && !common.isLocked && bedroom.TryLock(npc.gameObject),
                "owner lock attempts fail for public doors and still work on private doors");
            var executor = npc.GetComponent<NPCRoutineExecutor>() ?? npc.gameObject.AddComponent<NPCRoutineExecutor>();
            var lockAll = new RoutineArgument_LockAllDoors { routine = new NPCRoutine { executor = executor } };
            bedroom.isLocked = false;
            lockAll.OnArrivedAtInitialRoutineTargetPosition();
            check(!common.isLocked && !balcony.isLocked && bedroom.isLocked, "unmodified native LockAllDoors locks the private bedroom while leaving public rooms unlocked");
            common.isLocked = true;
            PropertyController.Dirty = true; PropertyController.Refresh();
            check(!common.isLocked, "refresh clears an existing lock on an explicitly public door");
            common.OnInteract(Player.Instance.gameObject);
            check(common.IsOpen, "a visitor opens a public property door without an owner key");
            check(!PropertyController.HasAccess(NPCName.Custom1), "public entry does not record a permanent NPC key grant");
            common.SetSpecialKey("Test special key"); common.isLocked = true;
            PropertyController.SyncObject(common);
            check(!common.isLocked && PropertyDoors.CanPlayerOpen(common), "explicit public access keeps even a previously keyed door unlocked");
            check(PropertyController.KnownProperties().Single(r => r.Name == "Test Tavern").PublicAccess &&
                !PropertyController.KnownProperties().Single(r => r.Name == "Test Tavern - Bedroom").PublicAccess,
                "detected properties distinguish public parents and private rooms");

            using (var stream = new MemoryStream())
            {
                using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true)) PropertyRule.Write(writer, PropertyStore.Rules);
                PropertyStore.RestoreRules(Array.Empty<PropertyRule>()); PropertyController.Reset();
                stream.Position = 0;
                using var reader = new BinaryReader(stream);
                PropertyStore.RestoreRules(PropertyRule.Read(reader)); PropertyController.Refresh();
                check(PropertyController.IsPublic(new(900, 900)) && !PropertyController.IsPublic(new(901, 900)) && PropertyController.IsPublic(new(902, 900)),
                    "version 3 save data restores public and nested private room settings");
            }
            foreach (int version in new[] { 1, 2 })
            {
                using var stream = new MemoryStream();
                using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
                {
                    writer.Write(version); writer.Write(1); writer.Write("Legacy House"); writer.Write(1); writer.Write("Fish");
                    if (version == 2) writer.Write(true);
                }
                stream.Position = 0;
                using var reader = new BinaryReader(stream);
                var rule = PropertyRule.Read(reader).Single();
                check(!rule.PublicAccess && rule.PlayerOwned == (version == 2) && rule.Owners.Single() == "Fish",
                    $"version {version} saves retain existing ownership and default to private doors");
            }
            bool fail = true;
            privateZone.BeforeRename = name => { if (fail && name.StartsWith("Other")) { fail = false; throw new IOException("simulated rename failure"); } };
            bool rejected = false;
            try { PropertyController.TransferProperty("Test Tavern", "Other", false); } catch (IOException) { rejected = true; }
            check(rejected && commonZone.zoneName == "Test Tavern - Common" && PropertyController.IsPublic(new(900, 900)) && !PropertyController.IsPublic(new(901, 900)),
                "failed transfers restore zone names and public/private settings");
            privateZone.BeforeRename = null;
            string transferred = PropertyController.TransferProperty("Test Tavern", "Other", false);
            check(common.owners.SequenceEqual(new[] { NPCName.Custom2 }) && bedroom.owners.SequenceEqual(common.owners) &&
                PropertyController.IsPublic(new(900, 900)) && !PropertyController.IsPublic(new(901, 900)) && PropertyController.IsPublic(new(902, 900)) && bedroom.isLocked,
                "NPC transfers preserve nested public/private policies and existing private door locks");
            transferred = PropertyController.TransferProperty(transferred, "", true);
            check(PropertyController.PlayerOwns(new(901, 900)) && PropertyController.IsPublic(new(900, 900)) && !PropertyController.IsPublic(new(901, 900)),
                "player acquisition preserves room policies while granting owner access");

            MapZone.Set(905, 900, "Global Test Shop - Counter"); var globalDoor = DoorAt(905);
            GlobalProperties.SaveRule("Global Test Shop", family, publicAccess: true);
            GlobalProperties.Initialize(path);
            check(GlobalProperties.Rules.Single().PublicAccess && !globalDoor.isLocked && PropertyController.IsPublic(new(905, 900)),
                "global public settings survive JSON reload and apply to named subareas");
            using (var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path)))
                check(json.RootElement.GetProperty("properties")[0].GetProperty("publicAccess").GetBoolean(), "global JSON records the publicAccess option");
            PropertyStore.SaveRule("Global Test Shop", family);
            check(!PropertyController.IsPublic(new(905, 900)) && globalDoor.TryLock(npc.gameObject), "a local private override takes priority over a global public shop");
            PropertyStore.DeleteRule("Global Test Shop");
            check(PropertyController.IsPublic(new(905, 900)) && !globalDoor.isLocked, "removing a local override restores global public access");
            PropertyStore.ForgetWorld(); PropertyController.Reset(); PropertyController.AfterLoad();
            check(PropertyController.IsPublic(new(905, 900)) && !PropertyController.IsPublic(new(900, 900)), "global public access crosses world changes while local policies do not");
            Plugin.EnabledSetting.Value = false;
            globalDoor.isLocked = true;
            check(PropertyDoors.AllowLock(globalDoor) && globalDoor.isLocked, "disabled mod does not enforce public door access");
            Plugin.EnabledSetting.Value = true; SerializationManager.loadingSave = true;
            check(PropertyDoors.AllowLock(globalDoor) && globalDoor.isLocked, "public policy does not modify door locks during save loading");
            SerializationManager.loadingSave = false; PropertyController.AfterLoad();
            check(!globalDoor.isLocked, "public door policy resumes after world load");
            string publicJson = File.ReadAllText(path);
            File.WriteAllText(path, "{\"version\":1,\"properties\":[{\"name\":\"Global Test Shop\",\"owners\":[\"Mara Vell\"]}]}");
            GlobalProperties.Reload();
            check(!GlobalProperties.Rules.Single().PublicAccess && globalDoor.TryLock(npc.gameObject), "old global JSON without publicAccess remains private");
            File.WriteAllText(path, publicJson); GlobalProperties.Reload();
            GlobalProperties.DeleteRule("Global Test Shop");
            globalDoor.isLocked = true; PropertyController.SyncObject(globalDoor);
            check(globalDoor.isLocked && !PropertyController.IsPublic(new(905, 900)), "removing public mapping restores normal lock behavior without imposing a lock");
        }
        finally
        {
            Plugin.EnabledSetting.Value = true; SerializationManager.loadingSave = false; npc.givenKeys = originalKeys;
            if (File.Exists(path)) File.Delete(path);
            GlobalProperties.ReloadSafely();
            if (Directory.Exists(directory)) Directory.Delete(directory);
            PropertyStore.SaveRule("Temporary test restore", new[] { "Mara Vell" });
            PropertyStore.RestoreRules(originalRules);
            WorldInfoManager.Instance.ownedPlots.Clear(); WorldInfoManager.Instance.ownedPlots.UnionWith(originalAccess);
            PropertyController.Reset(); PropertyController.Refresh();
        }
    }

    private static T At<T>(int x) where T : MonoBehaviour, new()
    {
        var go = new GameObject(); go.transform.position = new(x, 900);
        if (!Turfs.Objects.TryGetValue(go.transform.position, out var items)) Turfs.Objects[go.transform.position] = items = new();
        items.Add(go);
        return go.AddComponent<T>();
    }
    private static Door DoorAt(int x)
    {
        var door = At<Door>(x); door.isLocked = true; Door.allDoors.Add(door); return door;
    }
}
