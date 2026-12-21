using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace NamedNPCProperty;

internal static class PropertyDoors
{
    internal const int KnockRange = 12, BangRange = 24;
    private const string AnswerId = Plugin.PluginGuid + ".Answer:";
    private static readonly System.Reflection.FieldInfo KeyItem = AccessTools.Field(typeof(Door), "keyItem");
    private static readonly System.Reflection.FieldInfo Path = AccessTools.Field(typeof(PathfindingEntity), "path");

    internal static bool AllowLock(Door door)
    {
        PropertyController.SyncObject(door);
        return !PropertyController.IsPublic(door.transform.GetVector2IntPosition());
    }

    internal static Door[] RepairableVanillaDoors()
    {
        if (WorldInfoManager.Instance == null || Player.Instance == null || SerializationManager.loadingSave)
            return Array.Empty<Door>();
        PropertyController.Refresh();
        return Door.allDoors.Where(door =>
        {
            if (door == null || !door.gameObject.activeInHierarchy || !door.isLocked || door.owners == null || door.owners.Count != 0) return false;
            string label = MapZone.GetPositionZoneName(door.transform.GetVector2IntPosition());
            return VanillaProperties.Contains(label) && PropertyStore.Match(label) == null &&
                string.IsNullOrEmpty(KeyItem.GetValue(door) as string);
        }).ToArray();
    }

    internal static int RepairVanillaDoors()
    {
        var doors = RepairableVanillaDoors();
        foreach (var door in doors) door.isLocked = false;
        Plugin.Log.LogInfo($"Unlocked {doors.Length} ownerless, keyless doors in preserved vanilla zones at the player's request.");
        return doors.Length;
    }

    internal static bool CanPlayerOpen(Door door)
    {
        if (door == null || !door.gameObject.activeInHierarchy || !PropertyController.TryOwners(door.transform.GetVector2IntPosition(), out _)) return false;
        if (PropertyController.IsPublic(door.transform.GetVector2IntPosition())) return true;
        if (PropertyController.CanPlayerAccess(door.transform.GetVector2IntPosition())) return true;
        string key = KeyItem.GetValue(door) as string ?? "";
        return !string.IsNullOrEmpty(key) && Player.Instance.worldInventory?.inventory?.GetItemWithPredicate(i => i != null && i.name == key) != null;
    }

    internal static bool MayUnlock(Door door, GameObject caller) => MayUnlock(door, caller, out _);

    internal static bool MayUnlock(Door door, GameObject caller, out bool managed)
    {
        PropertyController.SyncObject(door);
        managed = door != null && door.gameObject.activeInHierarchy && PropertyController.TryOwners(door.transform.GetVector2IntPosition(), out _);
        return managed && Authorized(door!, caller);
    }

    private static bool Authorized(Door door, GameObject caller)
    {
        if (caller == null) return false;
        if (caller == Player.Instance.gameObject) return CanPlayerOpen(door);
        return caller.TryGetComponent<NeuralNPC>(out var npc) && door.owners != null && door.owners.Contains(npc.npcName);
    }

    // Return true only for a guest's temporary passage. The normal owner and
    // key paths still unlock doors exactly as they did before.
    internal static bool BeforeOpen(Door door, GameObject caller)
    {
        // Door.Deserialize opens saved doors with the door itself as caller.
        // Its saved owner list has not been read yet, so wait for the read hook.
        if (caller == door.gameObject) return false;
        PropertyController.SyncObject(door);
        if (!door.isLocked || door.IsOpen || !door.gameObject.activeInHierarchy ||
            !PropertyController.TryOwners(door.transform.GetVector2IntPosition(), out _)) return false;
        bool guest = !Authorized(door, caller);
        if (guest && !AnsweringDoor(door, caller)) return false;
        door.isLocked = false;
        return guest;
    }

    internal static void AfterOpen(Door door, bool temporary)
    {
        if (temporary && door != null) door.isLocked = true;
    }

    private static bool AnsweringDoor(Door door, GameObject caller)
    {
        if (caller == null || !caller.activeInHierarchy || !caller.TryGetComponent<NeuralNPC>(out _) ||
            !caller.TryGetComponent<NPCRoutineExecutor>(out var executor)) return false;
        var routine = executor.currentRoutine;
        if (routine?.id == null || !routine.id.StartsWith(AnswerId, StringComparison.Ordinal) ||
            routine.GetRoutineArgument<RoutineArgument_AnswerDoor>() == null) return false;

        // The native routine ID survives saving and suspended overrides. Only
        // the CURRENT answer may use the door, at the original property.
        var parts = routine.id.Substring(AnswerId.Length).Split(new[] { ':' }, 3);
        if (parts.Length != 3 || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x) ||
            !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y)) return false;
        var entrance = new Vector2Int(x, y);
        var here = caller.transform.GetVector2IntPosition();
        var next = door.transform.GetVector2IntPosition();
        if (Math.Abs((long)here.x - next.x) + Math.Abs((long)here.y - next.y) != 1 ||
            !PropertyController.OnResponseRoute(entrance, parts[2], here, next)) return false;
        if (next == entrance) return true;

        // A visitor in a bedroom may need to pass an interior door first.
        // Allow only the actual next path step, never a keyed shortcut.
        return string.IsNullOrEmpty(KeyItem.GetValue(door) as string) &&
            caller.TryGetComponent<PathfindingEntity>(out var mover) && mover.GetTargetPosition() == routine.targetPosition &&
            Path?.GetValue(mover) is Queue<Direction> path && path.Count != 0 && here.GetDirectionPosition(path.Peek()) == next;
    }

    internal static void ShowKnockDialog(Door door)
    {
        PropertyController.SyncObject(door);
        DialogBox.Instance.DisplayTextNoDialog("It's locked.", new DialogOption("Leave", null),
            new DialogOption("Unlock", () =>
            {
                if (!CanUse(door)) return;
                if (!CanPlayerOpen(door)) { DialogBox.Instance.DisplayTextNoDialog("You don't have the key."); return; }
                door.isLocked = false;
                AudioPlayer.Instance.PlayAudioAtPosition("sound_interaction_unlock", 1f, door.transform.GetVector2IntPosition());
                if (!door.IsOpen) door.OnInteract(Player.Instance.gameObject);
            }), new DialogOption("Knock on the Door", () => Knock(door, false)));
    }

    private static bool CanUse(Door door)
    {
        if (door == null || !door.gameObject.activeInHierarchy || Player.Instance == null || SerializationManager.loadingSave) return false;
        var doorPosition = door.transform.GetVector2IntPosition();
        var playerPosition = Player.Instance.transform.GetVector2IntPosition();
        if (Math.Abs(doorPosition.x - playerPosition.x) > 1 || Math.Abs(doorPosition.y - playerPosition.y) > 1)
        { DialogBox.Instance.DisplayTextNoDialog("Stand beside the door first."); return false; }
        if (!PropertyController.TryOwners(doorPosition, out _))
        { DialogBox.Instance.DisplayTextNoDialog("The property's ownership changed. Interact with the door again."); return false; }
        PropertyController.SyncObject(door);
        return door.isLocked && !door.IsOpen;
    }

    internal static void Knock(Door door, bool bang)
    {
        if (!CanUse(door)) return;
        var position = door.transform.GetVector2IntPosition();
        string? building = PropertyController.BuildingAt(position);
        if (building == null) return;
        var eligible = new List<(NeuralNPC npc, NPCRoutineExecutor executor)>();
        foreach (var occupant in PropertyController.LocalDoorOccupants(door, bang ? BangRange : KnockRange))
        {
            var executor = occupant.GetComponent<NPCRoutineExecutor>();
            if (executor?.currentRoutine == null) continue;
            if (executor.GetCurrentAndPreOverrideRoutines().Any(r => r.GetRoutineArgument<RoutineArgument_AnswerDoor>() != null))
            { DialogBox.Instance.DisplayTextNoDialog("You've already knocked."); return; }
            if (bang || !occupant.sleeping) eligible.Add((occupant, executor));
        }
        AudioPlayer.Instance.PlayAudioAtPosition(bang ? "sound_interaction_door_bang" : "sound_interaction_door_knock",
            1f, position);
        if (eligible.Count == 0)
        {
            if (bang) DialogBox.Instance.DisplayTextNoDialog("There doesn't seem to be anyone coming.");
            else DialogBox.Instance.DisplayTextNoDialog("There doesn't seem to be anyone coming.",
                new DialogOption("Leave", null), new DialogOption("Bang on the Door", () => Knock(door, true)));
            return;
        }
        var responder = eligible[UnityEngine.Random.Range(0, eligible.Count)];
        var npc = responder.npc;
        string action = bang ? "banging" : "knocking";
        DialogBox.Instance.DisplayTextNoDialog("You can hear shuffling inside.");
        npc.AddThingThatHappened(npc.GetFinalName() + " heard someone " + action + " on the door at " + building + ".");
        string activity = "answering the " + action + " at the door";
        responder.executor.StartOverrideRoutine(new NPCRoutine(activity, activity, activity,
            Player.Instance.transform.GetVector2IntPosition(), new RoutineArgument_AnswerDoor())
        {
            id = FormattableString.Invariant($"{AnswerId}{position.x}:{position.y}:{building}")
        });
    }
}
