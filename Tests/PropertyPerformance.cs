using System.Diagnostics;
using NamedNPCProperty;
using UnityEngine;

// Opt-in measurements. Test doubles exercise the production controller and editor
// data paths, without timing Unity rendering or imposing machine-specific limits.
internal static class PropertyPerformance
{
    internal static void Run()
    {
        WorldInfoManager.Instance = new GameObject().AddComponent<WorldInfoManager>();
        Player.Instance = new GameObject().AddComponent<Player>();
        for (int i = 0; i < 40; i++) Player.Instance.worldInventory.inventory.items.Add(new Item());
        PropertyStore.Register();
        for (int i = 0; i < 48; i++)
        {
            var npc = new GameObject().AddComponent<NeuralNPC>();
            npc.npcName = (NPCName)(i + 10);
            npc.finalName = "Resident " + i;
            npc.gameObject.AddComponent<CustomNPCHandler>();
            NeuralNPC.neuralNPCs[npc.npcName] = npc;
            string label = i % 2 == 0 ? "Estate " + i : npc.finalName + "'s House";
            if (i % 2 == 0) PropertyStore.SaveRule(label, new[] { npc.finalName }, refresh: false);
            for (int x = 0; x < 10; x++)
                for (int y = 0; y < 10; y++)
                    MapZone.Set(i * 15 + x, y, label + " - Room " + y / 5);
            for (int x = 0; x < 8; x++)
            {
                var go = new GameObject();
                go.transform.position = new(i * 15 + x, 0);
                Turfs.Objects[go.transform.position] = new() { go };
                if (x == 0) Door.allDoors.Add(go.AddComponent<Door>());
                else if (x == 1) Bed.beds.Add(go.AddComponent<Bed>());
                else if (x == 2) go.AddComponent<WorldItem>().owned = true;
                else Pickupable.allPickupables.Add(go.AddComponent<Pickupable>());
            }
        }
        PropertyController.Refresh();
        if (PropertyController.KnownProperties().Count != 48 || PropertyController.GetPositions((NPCName)10).Count != 100)
            throw new Exception("Unexpected benchmark world.");
        var square = Enumerable.Range(0, 10000).Select(i => new Vector2Int(i % 100, i / 100)).ToArray();
        Console.WriteLine("48 NPCs, 4,800 tiles, 96 room labels, 24 mappings, 384 objects, 40 inventory items");
        Measure("Periodic refresh", 10, () => { Time.unscaledTime += 3; PropertyController.Refresh(); });
        Measure("Forced refresh", 10, () => { PropertyController.Dirty = true; PropertyController.Refresh(); });
        Measure("Detected properties", 30, () => PropertyController.KnownProperties());
        Measure("Overview", 12, () => PropertyController.Summary());
        Measure("Absent owner lookup", 300, () => PropertyController.HasPropertyOverrides(NPCName.Orson));
        Measure("Room rule lookup", 1000, () => PropertyStore.Match("Estate 46 - Room 1"));
        Measure("100x100 plot", 10, () => PropertyRectangles.Build(square));
    }

    private static void Measure(string name, int iterations, Action run)
    {
        for (int i = 0; i < 5; i++) run();
        var samples = new List<(double time, long bytes)>();
        for (int sample = 0; sample < 5; sample++)
        {
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < iterations; i++) run();
            double time = Stopwatch.GetElapsedTime(start).TotalMicroseconds / iterations;
            samples.Add((time, (GC.GetAllocatedBytesForCurrentThread() - bytes) / iterations));
        }
        var median = samples.OrderBy(s => s.time).ElementAt(2);
        Console.WriteLine($"{name,-24} {median.time,10:F3} us  {median.bytes,10} B/call");
    }
}
