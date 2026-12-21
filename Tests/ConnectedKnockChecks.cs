using NamedNPCProperty;
using UnityEngine;

internal static class ConnectedKnockChecks
{
    internal static void Run(Action<bool, string> check)
    {
        PropertyController.Reset();
        PropertyStore.ForgetWorld();
        MapZone.Clear();
        WorldInfoManager.Instance = new GameObject().AddComponent<WorldInfoManager>();
        Player.Instance = new GameObject().AddComponent<Player>();
        Player.Instance.transform.position = new(-11, 40);
        var eveline = new GameObject().AddComponent<NeuralNPC>();
        eveline.npcName = (NPCName)95;
        eveline.finalName = "Eveline";
        eveline.gameObject.AddComponent<CustomNPCHandler>();
        NeuralNPC.neuralNPCs.Add(eveline.npcName, eveline);
        var ownerExecutor = eveline.gameObject.AddComponent<NPCRoutineExecutor>();
        var visitor = NeuralNPC.neuralNPCs[NPCName.Hayden];
        var guestExecutor = visitor.GetComponent<NPCRoutineExecutor>()!;
        guestExecutor.currentRoutine = new();
        guestExecutor.routines.Clear();
        visitor.sleeping = false;
        var mover = visitor.gameObject.AddComponent<PathfindingEntity>();
        var away = new Vector2Int(8000, 8000);
        var bedroom = new Vector2Int(-7, 40);
        visitor.transform.position = away;
        eveline.transform.position = bedroom;
        var front = MapZone.Set(-10, 40, "Eveline's House - Front");
        var hall = MapZone.Set(-9, 40, "EVELINE’S   House – Hall");
        var passage = MapZone.Set(-8, 40, "Eveline's House - Bedroom - Entrance");
        var room = MapZone.Set(-7, 40, "Eveline's House - Bedroom");
        var shop = MapZone.Set(-6, 40, "Eveline's Shop - Counter");
        MapZone.Set(-10, 42, front.zoneName);
        MapZone.Set(-11, 41, room.zoneName);
        MapZone.Set(away.x, away.y, "Eveline's House - Bedroom");
        static Door LockedDoor(int x, int y)
        {
            var door = new GameObject().AddComponent<Door>();
            door.transform.position = new(x, y);
            door.isLocked = true;
            Door.allDoors.Add(door);
            return door;
        }
        var entrance = LockedDoor(-10, 40);
        var inside = LockedDoor(-8, 40);
        var nextShop = LockedDoor(-6, 40);
        var detached = LockedDoor(-10, 42);
        void Refresh() { PropertyController.Dirty = true; PropertyController.Refresh(); }
        bool Hears(NeuralNPC npc) => PropertyController.LocalDoorOccupants(entrance, 12).Contains(npc);
        Refresh();
        check(Hears(eveline), "Eveline hears the front door from a connected bedroom across multiple normalized zone labels");
        PropertyDoors.Knock(entrance, false);
        check(ownerExecutor.Starts == 1 && ownerExecutor.currentRoutine!.argument is RoutineArgument_AnswerDoor,
            "an awake owner answers across automatic possessive room labels");
        ownerExecutor.currentRoutine = new();
        eveline.transform.position = shop.transform.position;
        check(!Hears(eveline), "an adjoining shop with the same owner and a shared plot edge is a separate property");
        eveline.transform.position = new(-11, 41);
        check(!Hears(eveline), "diagonal contact alone cannot join buildings");
        eveline.transform.position = new(-10, 42);
        check(!Hears(eveline), "a detached copy of the front zone is excluded even within hearing range");
        eveline.transform.position = away;
        PropertyDoors.Knock(entrance, true);
        check(ownerExecutor.Starts == 1 && DialogBox.Instance.Text.Contains("anyone coming"),
            "an owner in a distant property never answers a local bang");
        visitor.transform.position = bedroom;
        check(Hears(visitor) && !entrance.owners.Contains(visitor.npcName), "a visiting base-game NPC can hear the knock without door ownership");
        hall.zoneName = "Eveline's Shop - Rear";
        Time.unscaledTime += 3;
        check(!Hears(visitor), "changing a connecting tile to another property breaks the hearing path");
        hall.zoneName = "Eveline's House - Hall";
        PropertyStore.SaveRule("Eveline's House - Bedroom", new[] { "Other" });
        check(Hears(visitor) && inside.owners.Single() == NPCName.Custom2,
            "an explicit bedroom override joins its automatic parent without losing its own permissions");
        visitor.sleeping = true;
        int starts = guestExecutor.Starts;
        PropertyDoors.Knock(entrance, false);
        check(guestExecutor.Starts == starts && DialogBox.Instance.Options.Any(o => o.Label == "Bang on the Door"),
            "sleeping visitors wait for a bang");
        DialogBox.Instance.Options.Single(o => o.Label == "Bang on the Door").Callback!();
        var response = guestExecutor.currentRoutine!;
        check(guestExecutor.Starts == starts + 1 && response.argument is RoutineArgument_AnswerDoor &&
            response.targetPosition == Player.Instance.transform.position && visitor.Memories.Last().Contains("Eveline's House"),
            "a non-owner receives the native response at the caller's position and remembers whose property it was");
        visitor.sleeping = false;
        PropertyDoors.Knock(entrance, false);
        check(guestExecutor.Starts == starts + 1 && DialogBox.Instance.Text == "You've already knocked.",
            "a visitor already answering in another room prevents a duplicate response");
        check(!PropertyDoors.MayUnlock(entrance, visitor.gameObject) && !PropertyDoors.MayUnlock(inside, visitor.gameObject),
            "answering never gives a guest ordinary door-unlock rights");
        mover.target = response.targetPosition;
        mover.Next(Direction.Right);
        nextShop.OnInteract(visitor.gameObject);
        check(!nextShop.IsOpen && nextShop.isLocked, "a responder cannot open a door in the neighboring shop");
        inside.OnInteract(visitor.gameObject);
        check(!inside.IsOpen && inside.isLocked, "an unrelated interior door outside the next path step stays locked");
        mover.Next(Direction.Left);
        inside.SetSpecialKey("Private storage");
        inside.OnInteract(visitor.gameObject);
        check(!inside.IsOpen && inside.isLocked, "a special interior item-key requirement survives a passing response");
        inside.SetSpecialKey("");
        inside.OnInteract(visitor.gameObject);
        check(inside.IsOpen && inside.isLocked && inside.owners.Single() == NPCName.Custom2,
            "a guest passes a locked interior door on the active route without leaving it unlocked");
        inside.OnInteract(visitor.gameObject);
        var originalPassage = passage.zoneName;
        passage.zoneName = "Eveline's Shop - Annex";
        Refresh();
        inside.OnInteract(visitor.gameObject);
        check(!inside.IsOpen && inside.isLocked, "a property boundary change revokes guest passage while answering");
        passage.zoneName = originalPassage;
        Refresh();
        visitor.transform.position = hall.transform.position;
        mover.Next(Direction.Up);
        guestExecutor.routines.Add(response);
        guestExecutor.currentRoutine = new();
        entrance.OnInteract(visitor.gameObject);
        check(!entrance.IsOpen && entrance.isLocked, "a suspended answer cannot grant temporary passage");
        guestExecutor.routines.Clear();
        guestExecutor.currentRoutine = new() { argument = new RoutineArgument_AnswerDoor() };
        entrance.OnInteract(visitor.gameObject);
        check(!entrance.IsOpen, "an unrelated native answer routine cannot open the managed entrance");
        guestExecutor.currentRoutine = response;
        visitor.transform.position = new(-11, 41);
        detached.OnInteract(visitor.gameObject);
        check(!detached.IsOpen, "an answer cannot be reused at a detached copy of the same house");
        visitor.transform.position = hall.transform.position;
        entrance.OnInteract(visitor.gameObject);
        check(entrance.IsOpen && entrance.isLocked && entrance.owners.SequenceEqual(new[] { eveline.npcName }) &&
            !PropertyController.CanPlayerAccess(entrance.transform.position) && !visitor.givenKeys,
            "the selected visitor opens the knocked entrance without changing lock state, ownership or keys");
        var native = response.GetRoutineArgument<RoutineArgument_AnswerDoor>()!;
        int dialogs = visitor.Dialogs;
        visitor.transform.position = entrance.transform.position;
        native.OnPostProcessTurn();
        check(visitor.Dialogs == dialogs + 1, "the exported native answer routine starts dialog on arrival beside the player");
        native.OnAfterEndOfDialogCleanup();
        visitor.transform.position = hall.transform.position;
        entrance.IsOpen = false;
        entrance.OnInteract(visitor.gameObject);
        check(!entrance.IsOpen && entrance.isLocked && guestExecutor.currentRoutine != response,
            "the temporary passage ends with the native dialog");

        front.zoneName = "Eveline - House - Front";
        hall.zoneName = "Eveline - House - Hall";
        passage.zoneName = room.zoneName = "Eveline - House - Bedroom";
        shop.zoneName = "Eveline - Garage - Rear";
        visitor.transform.position = bedroom;
        eveline.transform.position = shop.transform.position;
        PropertyStore.SaveRule("Eveline - House - Bedroom", new[] { "Other" });
        check(Hears(visitor) && !Hears(eveline), "dash names join house rooms without joining the adjacent garage");
        front.zoneName = "River Inn - Front";
        hall.zoneName = "River Inn - Common";
        passage.zoneName = room.zoneName = "River Inn - Upstairs - Bedroom";
        PropertyStore.SaveRule("River Inn", new[] { "Eveline" });
        PropertyStore.SaveRule("River Inn - Common", new[] { "Other" }, publicAccess: true);
        PropertyStore.SaveRule("River Inn - Upstairs", new[] { "Other" });
        check(Hears(visitor) && PropertyController.IsPublic(hall.transform.position) && !PropertyController.IsPublic(bedroom),
            "a custom mapped property connects public and private rooms with independent ownership");
        visitor.transform.position = away;
        eveline.transform.position = bedroom;
        PropertyDoors.Knock(entrance, false);
        check(ownerExecutor.Starts == 2, "a custom NPC in a room assigned to someone else can answer");
        ownerExecutor.currentRoutine = new();
        PropertyStore.DeleteRule("River Inn");
        PropertyStore.SaveRule("River Inn - Front", new[] { "Eveline" });
        check(!Hears(eveline), "separate custom properties without a shared parent stay isolated");
        PropertyStore.SaveRule("River Inn", new[] { "Eveline" });
        check(Hears(eveline), "adding a shared parent invalidates connectivity even when all tile labels are unchanged");
        PropertyStore.SaveRule("River Inn - Front", Array.Empty<string>(), playerOwned: true);
        PropertyDoors.Knock(entrance, false);
        check(ownerExecutor.Starts == 3 && entrance.owners.Count == 0 && PropertyController.PlayerOwns(front.transform.position),
            "a visiting custom NPC can answer a player-owned entrance without acquiring ownership");
        NeuralNPC.neuralNPCs.Remove(eveline.npcName);
    }
}
