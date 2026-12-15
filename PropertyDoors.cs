using HarmonyLib;
using System;
using System.Linq;
using UnityEngine;

namespace NamedNPCProperty;

internal static class PropertyDoors
{
    internal const int KnockRange = 12, BangRange = 24;
    private static readonly System.Reflection.FieldInfo KeyItem = AccessTools.Field(typeof(Door), "keyItem");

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

    internal static void BeforeOpen(Door door, GameObject caller)
    {
        // Door.Deserialize opens saved doors with the door itself as caller.
        // Its saved owner list has not been read yet, so wait for the read hook.
        if (caller == door.gameObject) return;
        PropertyController.SyncObject(door);
        if (door.isLocked && !door.IsOpen && door.gameObject.activeInHierarchy &&
            PropertyController.TryOwners(door.transform.GetVector2IntPosition(), out _) && Authorized(door, caller)) door.isLocked = false;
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
        var residents = PropertyController.LocalDoorOwners(door, bang ? BangRange : KnockRange)
            .Where(n => n.GetComponent<NPCRoutineExecutor>()?.currentRoutine != null).ToList();
        // The duplicate check is local too: a different property's answer-door routine
        // cannot suppress a knock here.
        if (residents.Any(n => n.GetComponent<NPCRoutineExecutor>()!.GetCurrentAndPreOverrideRoutines()
            .Any(r => r.GetRoutineArgument<RoutineArgument_AnswerDoor>() != null)))
        { DialogBox.Instance.DisplayTextNoDialog("You've already knocked."); return; }
        AudioPlayer.Instance.PlayAudioAtPosition(bang ? "sound_interaction_door_bang" : "sound_interaction_door_knock",
            1f, door.transform.GetVector2IntPosition());
        var eligible = residents.Where(n => bang || !n.sleeping).ToList();
        if (eligible.Count == 0)
        {
            if (bang) DialogBox.Instance.DisplayTextNoDialog("There doesn't seem to be anyone coming.");
            else DialogBox.Instance.DisplayTextNoDialog("There doesn't seem to be anyone coming.",
                new DialogOption("Leave", null), new DialogOption("Bang on the Door", () => Knock(door, true)));
            return;
        }
        var npc = eligible[UnityEngine.Random.Range(0, eligible.Count)];
        string action = bang ? "banging" : "knocking";
        DialogBox.Instance.DisplayTextNoDialog("You can hear shuffling inside.");
        npc.AddThingThatHappened(npc.GetFinalName() + " heard someone " + action + " on " + npc.Pronouns.His() + " door.");
        string activity = "answering the " + action + " at the door";
        npc.GetComponent<NPCRoutineExecutor>()!.StartOverrideRoutine(new NPCRoutine(activity, activity, activity,
            Player.Instance.transform.GetVector2IntPosition(), new RoutineArgument_AnswerDoor()));
    }
}
