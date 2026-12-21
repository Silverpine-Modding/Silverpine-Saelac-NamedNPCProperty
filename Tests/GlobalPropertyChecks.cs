using NamedNPCProperty;
using UnityEngine;

internal static class GlobalPropertyChecks
{
    internal static void Run(Action<bool, string> check)
    {
        string directory = Path.Combine(Path.GetTempPath(), "NamedNPCProperty-tests-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(directory, "global-properties.json");
        var localRules = PropertyStore.Rules.ToArray();
        try
        {
            GlobalProperties.Initialize(path);
            check(File.Exists(path) && GlobalProperties.Rules.Count == 0, "first startup creates an empty global JSON without assigning any NPCs");
            GlobalProperties.SaveRule("  Test Family House  ", new[] { "Fish", "Mara Vell", "fish" });
            using (var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path)))
                check(json.RootElement.GetProperty("version").GetInt32() == 1 && json.RootElement.GetProperty("properties")[0].GetProperty("owners").GetArrayLength() == 2,
                    "global JSON uses a versioned readable schema and deduplicates owners");
            GlobalProperties.Initialize(path);
            check(GlobalProperties.Rules.Single().Owners.SequenceEqual(new[] { "Fish", "Mara Vell" }), "global family owners survive process-style reinitialization");
            MapZone.Set(800, 800, "Test Family House");
            MapZone.Set(801, 800, "Test Family House - Bedroom");
            MapZone.Set(802, 800, "Test Family Housewares");
            var go = new GameObject("global family door"); go.transform.position = new(800, 800);
            var door = go.AddComponent<Door>(); Door.allDoors.Add(door);
            var bedGo = new GameObject("bed"); bedGo.transform.position = new(801, 800);
            var bed = bedGo.AddComponent<Bed>(); Bed.beds.Add(bed);
            Refresh();
            var family = new[] { NPCName.Custom1, NPCName.Custom3 };
            check(door.owners.SequenceEqual(family) && family.Contains(bed.owner), "global family mappings assign every door owner and a valid bed owner");
            check(PropertyController.TryOwners(new(801, 800), out var owners) && owners.SequenceEqual(family) && !PropertyController.TryOwners(new(802, 800), out _),
                "global parents cover named subareas without claiming similar prefixes");
            check(PropertyStore.Rules.All(r => r.Name != "Test Family House"), "global creation does not add a save-specific mapping");
            GlobalProperties.SaveRule("Test Family House - Bedroom", new[] { "Other" });
            check(bed.owner == NPCName.Custom2 && door.owners.SequenceEqual(family), "more specific global rooms override their global parent");
            PropertyStore.SaveRule("Test Family House", new[] { "Hayden" });
            check(bed.owner == NPCName.Hayden && door.owners.SequenceEqual(new[] { NPCName.Hayden }), "save-specific parent overrides even a more specific global room");
            check(PropertyController.KnownProperties().Single(r => r.Name == "Test Family House - Bedroom").Owners.SequenceEqual(new[] { "Hayden" }),
                "detected property owners display the effective save override");
            GlobalProperties.SaveRule("Test Family House", new[] { "Fish", "Other" });
            check(bed.owner == NPCName.Hayden && door.owners.Single() == NPCName.Hayden, "editing global owners leaves a local override authoritative");
            PropertyStore.DeleteRule("Test Family House");
            check(bed.owner == NPCName.Custom2 && door.owners.SequenceEqual(new[] { NPCName.Custom2, NPCName.Custom3 }), "removing a local mapping reveals global defaults immediately");
            PropertyStore.SaveRule("Test Family House - Bedroom", new[] { "Mara Vell" });
            var guest = NeuralNPC.neuralNPCs[NPCName.Hayden];
            var previousPosition = guest.transform.position;
            guest.transform.position = bed.transform.position;
            check(PropertyController.LocalDoorOccupants(door, 12).Contains(guest) && !door.owners.Contains(guest.npcName),
                "a save-specific bedroom and a global family entrance share a building for visiting NPCs");
            guest.transform.position = previousPosition;
            GlobalProperties.DeleteRule("Test Family House - Bedroom");
            check(bed.owner == NPCName.Custom1, "removing a global mapping preserves a local room override");
            PropertyStore.DeleteRule("Test Family House - Bedroom");
            string unchangedGlobals = File.ReadAllText(path);
            string transferred = PropertyController.TransferProperty("Test Family House", "", true);
            check(PropertyController.PlayerOwns(new(800, 800)) && PropertyController.CanPlayerAccess(new(801, 800)) && door.owners.Count == 0,
                "a globally mapped house can be acquired by the player in the current save");
            check(File.ReadAllText(path) == unchangedGlobals && PropertyStore.Rules.Any(r => r.Name == transferred && r.PlayerOwned),
                "transfer renames tiles and writes only save-specific ownership");
            using (var stream = new MemoryStream())
            {
                using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true);
                PropertyRule.Write(writer, PropertyStore.Rules);
                stream.Position = 0;
                using var reader = new BinaryReader(stream);
                check(PropertyRule.Read(reader).All(r => r.Name != "Test Family House"), "global rules are not copied into saved world metadata");
            }
            PropertyStore.ForgetWorld(); PropertyController.Reset();
            WorldInfoManager.Instance = new GameObject().AddComponent<WorldInfoManager>();
            MapZone.Set(800, 800, "Test Family House"); MapZone.Set(801, 800, "Test Family House - Bedroom");
            PropertyController.AfterLoad();
            check(PropertyStore.Rules.Count == 0 && door.owners.SequenceEqual(new[] { NPCName.Custom2, NPCName.Custom3 }),
                "another world receives the global family mapping without the prior world's player transfer");
            GlobalProperties.SaveRule("Test Player Estate", Array.Empty<string>(), playerOwned: true);
            MapZone.Set(803, 800, "Test Player Estate"); Refresh();
            string originalPlayer = Player.Instance.playerName;
            Player.Instance.playerName = "Another Player";
            PropertyController.AfterLoad();
            check(PropertyController.PlayerOwns(new(803, 800)), "global player ownership targets each save's player without storing the character name");
            Player.Instance.playerName = originalPlayer;
            GlobalProperties.SaveRule("Test Missing Family", new[] { "An Absent NPC", "Fish" });
            MapZone.Set(804, 800, "Test Missing Family"); Refresh();
            check(PropertyController.TryOwners(new(804, 800), out owners) && owners.SequenceEqual(new[] { NPCName.Custom3 }), "missing family members are retained by name while loaded family members own the property");
            var absent = new GameObject().AddComponent<NeuralNPC>(); absent.npcName = NPCName.Orson; absent.finalName = "An Absent NPC";
            NeuralNPC.neuralNPCs[NPCName.Orson] = absent; Refresh();
            check(PropertyController.TryOwners(new(804, 800), out owners) && owners.Contains(NPCName.Orson), "global owner resolves when its NPC becomes available in the world");
            absent.finalName = "Fish"; Refresh();
            check(PropertyController.TryOwners(new(804, 800), out owners) && owners.Length == 0, "ambiguous full names never assign global property to an arbitrary NPC");
            NeuralNPC.neuralNPCs.Remove(NPCName.Orson);

            MapZone.Set(805, 800, "Redmere House - Test Room"); Refresh();
            check(!PropertyController.TryOwners(new(805, 800), out _), "vanilla family names are preserved until explicitly mapped");
            GlobalProperties.SaveRule("Redmere House", new[] { "Fish", "Mara Vell" });
            check(PropertyController.TryOwners(new(805, 800), out owners) && owners.SequenceEqual(family), "an explicit global family mapping can deliberately override native property preservation");
            var repairGo = new GameObject(); repairGo.transform.position = new(805, 800);
            var repairDoor = repairGo.AddComponent<Door>(); repairDoor.isLocked = true; Door.allDoors.Add(repairDoor);
            Plugin.EnabledSetting.Value = false;
            check(!PropertyDoors.RepairableVanillaDoors().Contains(repairDoor), "public-door repair excludes globally mapped native names even while the mod is disabled");
            Plugin.EnabledSetting.Value = true;
            GlobalProperties.DeleteRule("Redmere House");
            check(!PropertyController.TryOwners(new(805, 800), out _), "removing an explicit global native mapping restores vanilla handling");

            GlobalProperties.SaveRule("Quoted \"Family\" – Café", new[] { "O'Brien", "Mara Vell" });
            GlobalProperties.Reload();
            check(GlobalProperties.Rules.Any(r => r.Name == "Quoted \"Family\" - Café" && r.Owners.Contains("O'Brien")), "JSON roundtrips quotes, apostrophes, and Unicode names");
            GlobalProperties.SaveRule("Renamed Global House", new[] { "Fish" }, "Test Family House");
            check(GlobalProperties.Rules.All(r => r.Name != "Test Family House") && door.owners.Count == 0, "renaming a global rule releases the old tile name without renaming world tiles");
            string validJson = File.ReadAllText(path);
            int validCount = GlobalProperties.Rules.Count;
            string[] invalidFiles = {
                "{ broken", "null", "{}", "{\"version\":2,\"properties\":[]}", "{\"version\":1,\"properties\":null}",
                "{\"version\":1,\"properties\":[]} trailing", "{\"version\":1,\"properties\":[]}{}",
                "{\"version\":1,\"properties\":[null]}", "{\"version\":1,\"properties\":[{\"name\":\"X\"}]}",
                "{\"version\":1,\"properties\":[{\"name\":\"X\",\"owners\":null}]}",
                "{\"version\":1,\"properties\":[{\"name\":\"X\",\"owners\":[\"\"]}]}",
                "{\"version\":1,\"properties\":[{\"name\":\"X\",\"owners\":[]}]}",
                "{\"version\":1,\"properties\":[{\"name\":\"X\",\"owners\":[\"Fish\"]},{\"name\":\" x \",\"owners\":[\"Fish\"]}]}"
            };
            foreach (string invalid in invalidFiles)
            {
                File.WriteAllText(path, invalid);
                GlobalProperties.ReloadSafely();
                bool rejected = false;
                try { GlobalProperties.SaveRule("Never overwrite", new[] { "Fish" }); } catch { rejected = true; }
                check(rejected && GlobalProperties.Rules.Count == validCount && File.ReadAllText(path) == invalid,
                    "invalid global JSON preserves the active snapshot and cannot be overwritten by the editor: " + invalid);
            }
            File.WriteAllText(path, validJson);
            using (var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                bool rejected = false;
                try { GlobalProperties.SaveRule("Blocked write", new[] { "Fish" }); } catch (IOException) { rejected = true; }
                check(rejected && GlobalProperties.Rules.Count == validCount && File.ReadAllText(path) == validJson,
                    "failed file replacement leaves both active global rules and the existing JSON unchanged");
            }
            check(Directory.GetFiles(directory, "*.tmp").Length == 0, "failed writes clean up their temporary file");
            File.WriteAllText(path, "{\"version\":1,\"properties\":[{\"name\":\"Manual Rule\",\"owners\":[\"Fish\"]}]}");
            GlobalProperties.SaveRule("Editor Rule", new[] { "Other" });
            check(GlobalProperties.Rules.Count == 2 && GlobalProperties.Rules.Any(r => r.Name == "Manual Rule"), "GUI edits preserve external JSON changes made since the previous reload");
            File.WriteAllText(path, "{\"version\":1,\"properties\":[]}");
            PropertyController.AfterLoad();
            check(GlobalProperties.Rules.Count == 0, "world load reloads external global JSON edits");
        }
        finally
        {
            Plugin.EnabledSetting.Value = true;
            if (File.Exists(path)) File.Delete(path);
            GlobalProperties.ReloadSafely();
            if (Directory.Exists(directory)) Directory.Delete(directory);
            PropertyStore.SaveRule("Temporary restore", new[] { "Fish" });
            PropertyStore.RestoreRules(localRules);
            Refresh();
        }
    }

    private static void Refresh() { PropertyController.Dirty = true; PropertyController.Refresh(); }
}
