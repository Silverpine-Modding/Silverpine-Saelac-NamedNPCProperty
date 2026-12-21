using Mono.Cecil;
using NamedNPCProperty;
using UnityEngine;

try
{
if (args.Contains("--benchmark")) { PropertyPerformance.Run(); return; }
int passed = 0;
void Check(bool condition, string description)
{
    if (!condition) throw new Exception("FAIL: " + description);
    passed++;
    Console.WriteLine("PASS: " + description);
}
void Reject<TException>(Action action, string description) where TException : Exception
{
    try { action(); }
    catch (TException) { Check(true, description); return; }
    Check(false, description);
}
T Put<T>(int x, int y, string name = "") where T : MonoBehaviour, new()
{
    var go = new GameObject(name);
    go.transform.position = new(x, y);
    var component = go.AddComponent<T>();
    if (!Turfs.Objects.TryGetValue(new(x, y), out var objects)) Turfs.Objects[new(x, y)] = objects = new();
    objects.Add(go);
    if (component is Bed bed) Bed.beds.Add(bed);
    if (component is Door door) Door.allDoors.Add(door);
    if (component is Pickupable furniture) Pickupable.allPickupables.Add(furniture);
    return component;
}
NeuralNPC NPC(NPCName id, string name)
{
    var npc = Put<NeuralNPC>(-100, -100);
    npc.npcName = id; npc.finalName = name;
    if (npc.IsCustomNPC()) npc.gameObject.AddComponent<CustomNPCHandler>();
    NeuralNPC.neuralNPCs[id] = npc;
    return npc;
}
void Refresh() { PropertyController.Dirty = true; PropertyController.Refresh(); }

var names = new PropertyNames();
names.Add("Hayden", 1); names.Add("Mara Vell", 2); names.Add("Anne-Marie", 3);
names.Add("James", 5); names.Add("O'Brien", 6);
foreach (var label in new[] { "Hayden - House", "Hayden - Garage", "  HAYDEN   –  Garden ", "Hayden — Garage - Upstairs", "Hayden's House", "Hayden’s Cottage" })
    Check(names.TryResolve(label, out int id, out _) && id == 1, "recognizes " + label);
Check(names.TryResolve("Mara Vell - Smithy", out var full, out _) && full == 2, "full custom name with arbitrary property type");
Check(names.TryResolve("Anne-Marie - House", out var hyphenated, out _) && hyphenated == 3, "hyphenated NPC names");
foreach (var label in new[] { "Hayden's shop - Front", "Hayden's tavern - Comon", "Hayden's Garage", "Hayden's Housewares", "Hayden's Iron & Oak - Back Room", "  HAYDEN’S   SHOP  —  Front ", "Hayden's Odd Little Place - Back Corner", "Hayden's Favorite Spot", "Hayden's - Front", "Hayden's -" })
    Check(names.TryResolve(label, out int id, out _) && id == 1, "recognizes arbitrary possessive property " + label);
Check(names.TryResolve("Mara Vell's tavern - Comon", out var tavernOwner, out _) && tavernOwner == 2, "full custom NPC name with a freely spelled room label");
Check(names.TryResolve("James' shop - Front", out var apostropheOwner, out _) && apostropheOwner == 5, "apostrophe-only possessive after an s-ending name");
Check(names.TryResolve("O'Brien's Forge - Yard", out var apostropheName, out _) && apostropheName == 6, "NPC name containing an apostrophe");
foreach (var label in new[] { "Hayden", "Hayden -", "Haydenville - House", "Mara - House", "Hayden's", "Hayden's   ", "Haydenville's Shop - Front", "Mara's Tavern - Comon", "Somewhere - Hayden - House", "Somewhere - Hayden's Shop" })
    Check(!names.TryResolve(label, out _, out _), "rejects incomplete/nonmatching label " + label);
names.Add("Mara Vell", 4);
Check(!names.TryResolve("Mara Vell - House", out _, out var ambiguous) && ambiguous, "duplicate display names never assign an arbitrary NPC");
Check(!names.TryResolve("Mara Vell's tavern - Comon", out _, out ambiguous) && ambiguous, "duplicate display names are also rejected for possessive properties");
names.Add("Hayden's Twin", 7);
Check(!names.TryResolve("Hayden's Twin's Shop - Front", out _, out ambiguous) && ambiguous, "overlapping possessive NPC names do not silently select an owner");

WorldInfoManager.Instance = new GameObject().AddComponent<WorldInfoManager>();
Player.Instance = new GameObject().AddComponent<Player>();
var hayden = NPC(NPCName.Hayden, "Hayden");
var mara = NPC(NPCName.Custom1, "Mara Vell");
var other = NPC(NPCName.Custom2, "Other");
var oldPlot = new GameObject().AddComponent<Plot>();
oldPlot.owners.Add(NPCName.Hayden);
oldPlot.bounds = new BoundsInt(-5, -5, 0, 2, 2, 1);
MapZone.Set(10, 10, "Hayden - Garage");
MapZone.Set(11, 10, "Hayden - Garage");
MapZone.Set(10, 11, "Hayden - Garage");
MapZone.Set(20, 20, "Mara Vell's tavern - Comon");
var door = Put<Door>(10, 10); door.isLocked = true;
var bed = Put<Bed>(11, 10, "bed");
var chair = Put<Pickupable>(10, 11); chair.owned = false;
var neighbor = Put<Door>(11, 11);
var customDoor = Put<Door>(20, 20);
var oldBed = Put<Bed>(-5, -5, "bed"); oldBed.owner = NPCName.Hayden;
var dropped = Put<WorldItem>(10, 10); dropped.owned = false;
var ownedItem = Put<WorldItem>(10, 10); ownedItem.owned = true;
Refresh();
Check(PropertyController.TryOwner(new(10, 10), out var owner) && owner == NPCName.Hayden, "existing NPC acquires a garage");
Check(Plot.allPlots.Contains(oldPlot) && oldPlot.bounds.xMin == -5 && oldPlot.owners.SequenceEqual(new[] { NPCName.Hayden }), "native property remains unchanged");
Check(door.owners.SequenceEqual(new[] { NPCName.Hayden }) && bed.owner == NPCName.Hayden, "garage doors and beds receive native owner IDs");
Check(customDoor.owners.SequenceEqual(new[] { NPCName.Custom1 }), "possessive tavern/room name assigns the custom NPC's door ownership");
Check(door.isLocked, "ownership synchronization preserves the door's lock state");
Check(chair.owned && !dropped.owned && ownedItem.owned, "furniture is protected while loose dropped items remain unowned");
Check(neighbor.owners.Count == 0 && !PropertyController.TryOwner(new(11, 11), out _), "L-shaped property excludes unlabeled corner");
Check(!Plot.allPlots.Any(p => p.bounds.Contains(new(11, 11, 0))), "generated native plots do not fill an irregular property's gaps");
Check(!PropertyController.GetPositions(NPCName.Hayden).Contains(new(-3, -5)), "native rectangle's exclusive upper boundary stays outside the property");
Check(PropertyController.FindObjects(NPCName.Hayden, g => g.name == "bed").Count == 2, "property searches include both existing home and new garage");
Check(!PropertyController.HasAccess(NPCName.Hayden), "naming property alone grants the player no access");

hayden.givenKeys = true;
Refresh();
Check(PropertyController.HasAccess(NPCName.Hayden) && WorldInfoManager.Instance.ownedPlots.Contains(NPCName.Hayden), "previously gifted key unlocks newly named property");
Check(!chair.owned && !ownedItem.owned, "key access releases named property's furniture and owned items");
MapZone.Set(30, 30, "Hayden - Garden"); Refresh();
Check(PropertyController.TryOwner(new(30, 30), out _) && PropertyController.HasAccess(NPCName.Hayden), "later property additions share the existing key");

var reapplyDoor = PropertyController.BeforeSerialize(door);
Check(door.owners.Count == 0, "save/export sees original door ownership");
reapplyDoor.Restore();
Check(door.owners.Single() == NPCName.Hayden, "runtime owner restored after serialization");
var reapplyBed = PropertyController.BeforeSerialize(bed);
Check(bed.owner == NPCName.None, "save/export does not bake derived bed ownership");
reapplyBed.Restore();
Check(bed.owner == NPCName.Hayden, "bed runtime owner restored after serialization");
var reapplyChair = PropertyController.BeforeSerialize(chair); reapplyChair.Restore();

MapZone.Set(10, 10, "Mara Vell - Shed"); Refresh();
Check(door.owners.SequenceEqual(new[] { NPCName.Custom1 }) && !PropertyController.HasAccess(NPCName.Custom1), "renamed tile transfers to the new NPC without inheriting the old owner's access");
Check(!PropertyController.GetPositions(NPCName.Hayden).Contains(new(10, 10)), "previous owner loses reassigned tile");
MapZone.Set(11, 10, "Public Park"); Refresh();
Check(bed.owner == NPCName.None && !PropertyController.TryOwner(new(11, 10), out _), "removing property label restores original bed ownership");

Player.Instance.worldInventory.inventory.items.Add(new Item { key = new() { target = NPCName.Custom1 } });
Check(PropertyController.HasAccess(NPCName.Custom1), "a physical NPC key is recognized even without a prior unlock flag");
Player.Instance.worldInventory.inventory.items.Clear();
Check(!PropertyController.HasAccess(NPCName.Custom1), "temporary physical-key access ends when key is removed without a gift/unlock flag");
mara.relationshipLevel = 79;
PropertyController.OnNewDay(1);
Check(!WalkUpManager.Instance.Queued.ContainsKey(NPCName.Custom1), "custom NPC below relationship 80 cannot offer key");
mara.relationshipLevel = 80; other.relationshipLevel = 100;
PropertyController.OnNewDay(2);
Check(WalkUpManager.Instance.Queued[NPCName.Custom1] is Confrontation_GiveKeys, "custom NPC at relationship 80 uses the existing key-giving event for a workshop/shed");
Check(!WalkUpManager.Instance.Queued.ContainsKey(NPCName.Custom2), "custom NPC without property receives no key event");
Check(!WalkUpManager.Instance.Queued.ContainsKey(NPCName.Hayden), "plugin key scheduler leaves base NPCs alone");
var queued = WalkUpManager.Instance.Queued[NPCName.Custom1];
PropertyController.OnNewDay(3);
Check(ReferenceEquals(queued, WalkUpManager.Instance.Queued[NPCName.Custom1]), "key offer is not duplicated or replaced while queued");
WalkUpManager.Instance.Queued.Clear();
var executor = mara.gameObject.AddComponent<NPCRoutineExecutor>();
executor.routines.Add(new() { argument = new RoutineArgument_SeekPlayerAndTalk(new Confrontation_GiveKeys()) });
PropertyController.OnNewDay(4);
Check(WalkUpManager.Instance.Queued.Count == 0, "active or temporarily suspended key offer is not duplicated at midnight");
executor.routines.Clear();
var otherEvent = new object();
WalkUpManager.Instance.Queued[NPCName.Custom1] = otherEvent;
PropertyController.OnNewDay(4);
Check(ReferenceEquals(otherEvent, WalkUpManager.Instance.Queued[NPCName.Custom1]), "another pending NPC event is never overwritten by a key offer");
WalkUpManager.Instance.Queued.Clear(); mara.givenKeys = true;
PropertyController.OnNewDay(4);
Check(WalkUpManager.Instance.Queued.Count == 0 && PropertyController.HasAccess(NPCName.Custom1), "already-gifted key gives permanent access without repeated offers");
PropertyController.Reset();
Check(door.owners.Count == 0 && oldBed.owner == NPCName.Hayden && Plot.allPlots.SequenceEqual(new[] { oldPlot }), "reset restores derived ownership and removes only generated plots");
PropertyController.AfterLoad();
Check(door.owners.Single() == NPCName.Custom1 && PropertyController.HasAccess(NPCName.Custom1), "reload reconstructs current named ownership and saved key access");
Plugin.EnabledSetting.Value = false; PropertyController.Reset();
Check(!PropertyController.TryOwner(new(10, 10), out _) && door.owners.Count == 0, "disabling plugin removes derived ownership");

Plugin.EnabledSetting.Value = true;
hayden.givenKeys = mara.givenKeys = false;
WorldInfoManager.Instance.ownedPlots.Clear();
PropertyStore.Register();
Check(Silverpine.ModdingTools.SerializablePrefabs.Options.ExcludeTemplateFromSaves && Silverpine.ModdingTools.SerializablePrefabs.Options.ActivateLoadedInstances,
    "world ownership data uses the framework's template exclusion and restore lifecycle");
MapZone.Set(40, 40, "Family House");
MapZone.Set(41, 40, "Family House - Kitchen");
MapZone.Set(42, 40, "Family House - Guest Wing");
MapZone.Set(43, 40, "Family Housewares");
var sharedDoor = Put<Door>(40, 40);
var sharedBed = Put<Bed>(41, 40);
var sharedChair = Put<Pickupable>(41, 40);
PropertyStore.SaveRule("Family House", new[] { "Hayden", "Mara Vell" });
Check(PropertyController.TryOwners(new(40, 40), out var sharedOwners) && sharedOwners.SequenceEqual(new[] { NPCName.Hayden, NPCName.Custom1 }), "arbitrary property name supports multiple owners");
Check(sharedDoor.owners.SequenceEqual(sharedOwners) && sharedOwners.Contains(sharedBed.owner), "shared door has every owner and native bed retains a valid group owner");
Check(PropertyController.TryOwners(new(41, 40), out var kitchenOwners) && kitchenOwners.SequenceEqual(sharedOwners), "custom property rule includes named subareas");
Check(!PropertyController.TryOwners(new(43, 40), out _), "custom property prefix does not claim similarly named places");
Check(!PropertyController.HasAccess(sharedOwners) && sharedChair.owned, "shared property is protected before any key grant");
mara.givenKeys = true; Refresh();
Check(PropertyController.HasAccess(sharedOwners) && !sharedChair.owned, "second owner's gifted key enables shared property furniture and bed access");
Check(!PropertyController.HasAccess(NPCName.Hayden), "co-owner key does not grant access to the other NPC's separate properties");
Check(PropertyController.GetPositions(NPCName.Hayden).Contains(new(41, 40)) && PropertyController.GetPositions(NPCName.Custom1).Contains(new(41, 40)), "each co-owner's native property searches include shared rooms");
PropertyStore.SaveRule("Family House - Guest Wing", new[] { "Other" });
Check(PropertyController.TryOwners(new(42, 40), out var wingOwners) && wingOwners.SequenceEqual(new[] { NPCName.Custom2 }), "specific subarea ownership overrides the parent property rule");
PropertyStore.SaveRule("Family House", new[] { "Mara Vell" });
Check(sharedDoor.owners.SequenceEqual(new[] { NPCName.Custom1 }), "editing a mapping removes untagged owners from its doors");
PropertyStore.SaveRule("Hayden - Garage", new[] { "Mara Vell", "Other" });
Check(PropertyController.TryOwners(new(10, 11), out var overrideOwners) && overrideOwners.SequenceEqual(new[] { NPCName.Custom1, NPCName.Custom2 }), "explicit owners override automatic NPC-name ownership");
PropertyStore.DeleteRule("Hayden - Garage");
Check(PropertyController.TryOwner(new(10, 11), out var autoOwner) && autoOwner == NPCName.Hayden, "removing custom mapping restores automatic matching");
PropertyStore.SaveRule("Family House", new[] { "Hayden", "Mara Vell" });
byte[] savedRules;
using (var stream = new MemoryStream())
{
    using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true);
    PropertyRule.Write(writer, PropertyStore.Rules);
    savedRules = stream.ToArray();
}
PropertyStore.ForgetWorld(); PropertyController.Reset(); Refresh();
Check(PropertyStore.Rules.Count == 0 && !PropertyController.TryOwners(new(40, 40), out _), "switching to a world without metadata does not leak custom ownership");
var restoredStore = UnityEngine.Object.Instantiate(Silverpine.ModdingTools.SerializablePrefabs.Template).GetComponent<PropertyStore>()!;
using (var reader = new BinaryReader(new MemoryStream(savedRules))) restoredStore.Deserialize(reader);
Silverpine.ModdingTools.SerializablePrefabs.Options.OnInstanceRestored!(restoredStore.gameObject);
restoredStore.gameObject.SetActive(true); Refresh();
Check(PropertyStore.Rules.Count == 2 && sharedDoor.owners.SequenceEqual(new[] { NPCName.Hayden, NPCName.Custom1 }), "per-world serialized mappings restore both owners and specific subarea rules");
Check(restoredStore.GetComponent<TurfRegistrar>()!.preventRegistration, "restored invisible metadata cannot remain a turf/pathfinding target");
PropertyStore.SaveRule("Renamed Estate", new[] { "Other" }, "Family House");
Check(PropertyStore.Rules.Any(r => r.Name == "Renamed Estate") && PropertyStore.Rules.All(r => r.Name != "Family House"), "editing a custom property's match name removes the previous mapping");
Check(!PropertyController.TryOwners(new(40, 40), out _), "renamed mapping releases tiles with its old name");
MapZone.Set(50, 50, "Shared Shop");
PropertyStore.SaveRule("Shared Shop", new[] { "Mara Vell", "Other" });
mara.givenKeys = other.givenKeys = false; mara.relationshipLevel = other.relationshipLevel = 80;
WalkUpManager.Instance.Queued.Clear(); PropertyController.OnNewDay(5);
Check(WalkUpManager.Instance.Queued.ContainsKey(NPCName.Custom1) && WalkUpManager.Instance.Queued.ContainsKey(NPCName.Custom2), "each eligible custom co-owner can offer their own key");

// Transfers change the actual saved tile labels, retaining property and room text.
Check(PropertyNames.GetPropertyName("Hayden - Garage - Front", "Hayden") == "Hayden - Garage", "dash labels group rooms under the building, not the NPC's entire estate");
Check(PropertyNames.GetPropertyName("Hayden’s tavern - Comon", "Hayden") == "Hayden's tavern", "possessive labels retain arbitrary property text when grouping rooms");
Check(PropertyNames.RenameForOwner("James' Forge", "Mara Vell", new[] { "James" }) == "Mara Vell's Forge", "transfer handles apostrophe-only possessive owners");
Check(PropertyNames.RenameForOwner("O'Brien's House", "Other", new[] { "O'Brien" }) == "Other's House", "transfer recognizes apostrophes inside the full owner's name");
Check(PropertyNames.RenameForOwner("Hayden's Twin's Shop", "Other", new[] { "Hayden", "Hayden's Twin" }) == "Other's Shop", "renaming uses the complete longest known owner name");
Player.Instance.playerName = "Rowan";
WorldInfoManager.Instance.ownedPlots.Clear(); Player.Instance.worldInventory.inventory.items.Clear();
hayden.givenKeys = mara.givenKeys = other.givenKeys = false;
var transferFront = MapZone.Set(60, 60, "Hayden's tavern - Front");
var transferCommon = MapZone.Set(61, 60, "Hayden's tavern - Comon");
var transferBed = Put<Bed>(61, 60);
var transferDoor = Put<Door>(60, 60); transferDoor.isLocked = true;
var transferChair = Put<Pickupable>(61, 60);
PropertyStore.SaveRule("Hayden's tavern - Comon", new[] { "Other" });
Refresh();
Check(PropertyController.KnownProperties().Any(r => r.Name == "Hayden's tavern"), "detected property list includes automatically named buildings");
Reject<InvalidOperationException>(() => PropertyController.TransferProperty("Hayden's tavern", "Mara Vell", false), "destination collision cannot silently merge two existing properties");
Check(transferFront.zoneName == "Hayden's tavern - Front" && transferCommon.zoneName == "Hayden's tavern - Comon", "rejected collision leaves source tiles unchanged");
MapZone.Set(20, 20, "Mara Vell's shop - Comon");
string moved = PropertyController.TransferProperty("Hayden's tavern", "Mara Vell", false);
Check(moved == "Mara Vell's tavern" && transferFront.zoneName == "Mara Vell's tavern - Front" && transferCommon.zoneName == "Mara Vell's tavern - Comon", "NPC transfer renames all matching tiles while preserving Front and Comon suffixes");
Check(transferDoor.owners.SequenceEqual(new[] { NPCName.Custom1 }) && transferBed.owner == NPCName.Custom1, "transfer immediately updates door and bed owners");
Check(PropertyStore.Rules.All(r => !r.Name.StartsWith("Hayden's tavern")) && PropertyStore.Rules.Single(r => r.Name == moved).Owners.SequenceEqual(new[] { "Mara Vell" }), "transfer removes old and subarea owner overrides");
Check(MapZone.GetPositionZoneName(new(30, 30)) == "Hayden - Garden" && MapZone.GetPositionZoneName(new(20, 20)) == "Mara Vell's shop - Comon", "transfer leaves other buildings and preexisting labels alone");
Check(!PropertyDoors.MayUnlock(transferDoor, hayden.gameObject) && PropertyDoors.MayUnlock(transferDoor, mara.gameObject) && !PropertyDoors.MayUnlock(transferDoor, other.gameObject), "only current NPC owners can unlock a transferred door, including custom NPC callers");
Player.Instance.worldInventory.inventory.items.Add(new Item { key = new() { target = NPCName.Hayden } });
Check(!PropertyController.CanPlayerAccess(new(60, 60)) && !PropertyDoors.CanPlayerOpen(transferDoor), "former owner's physical key does not grant transferred property access");
Player.Instance.worldInventory.inventory.items.Clear();
mara.givenKeys = true; Refresh();
Check(PropertyController.CanPlayerAccess(new(60, 60)) && !transferChair.owned, "new owner's previously gifted key covers transferred property immediately");
mara.givenKeys = false; WorldInfoManager.Instance.ownedPlots.Clear(); Refresh();

moved = PropertyController.TransferProperty(moved, "", true);
Check(moved == "Rowan's tavern" && transferFront.zoneName == "Rowan's tavern - Front" && transferCommon.zoneName == "Rowan's tavern - Comon", "transfer to player uses the character's name and retains every room suffix");
Check(PropertyController.PlayerOwns(new(60, 60)) && PropertyController.CanPlayerAccess(new(61, 60)) && !transferChair.owned, "player ownership grants immediate building, bed-permission, and furniture access without a key");
Check(transferDoor.owners.Count == 0 && transferBed.owner == NPCName.None && !PropertyController.TryOwner(new(60, 60), out _), "player-only property clears NPC door/bed ownership and safely handles empty owner lists");
Check(!WorldInfoManager.Instance.ownedPlots.Contains(NPCName.None) && !Plot.allPlots.Any(p => p.owners.Contains(NPCName.None)), "player transfer does not accidentally unlock or assign the unrelated native shed");
PropertyDoors.BeforeOpen(transferDoor, Player.Instance.gameObject);
Check(!transferDoor.isLocked, "player can open their transferred locked door without a key");
Check(!PropertyDoors.MayUnlock(transferDoor, mara.gameObject), "former custom owner loses door unlock rights after a player transfer");
using (var stream = new MemoryStream())
{
    using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true)) PropertyRule.Write(writer, PropertyStore.Rules);
    stream.Position = 0;
    using var reader = new BinaryReader(stream);
    var roundTrip = PropertyRule.Read(reader);
    Check(roundTrip.Single(r => r.Name == moved).PlayerOwned && roundTrip.Single(r => r.Name == moved).Owners.Count == 0, "world metadata preserves player ownership with no NPC sentinel");
    PropertyStore.RestoreRules(roundTrip); PropertyController.Reset(); Refresh();
    Check(PropertyController.PlayerOwns(new(61, 60)) && transferBed.owner == NPCName.None, "saved player ownership reconstructs room and bed rights after a controller reset");
}
using (var stream = new MemoryStream())
{
    using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
    { writer.Write(1); writer.Write(1); writer.Write("Old Shared House"); writer.Write(2); writer.Write("Hayden"); writer.Write("Other"); }
    stream.Position = 0;
    using var reader = new BinaryReader(stream);
    var legacy = PropertyRule.Read(reader).Single();
    Check(!legacy.PlayerOwned && legacy.Owners.SequenceEqual(new[] { "Hayden", "Other" }), "existing version 1 saves migrate without gaining player ownership");
}
moved = PropertyController.TransferProperty(moved, "Other", false);
Check(moved == "Other's tavern" && !PropertyController.PlayerOwns(new(60, 60)) && !PropertyController.CanPlayerAccess(new(61, 60)) && transferChair.owned, "transferring player property to another NPC removes direct player access");
Check(transferDoor.owners.SequenceEqual(new[] { NPCName.Custom2 }) && transferBed.owner == NPCName.Custom2, "player-to-NPC transfer updates every object owner again");
Player.Instance.worldInventory.inventory.items.Add(new Item { key = new() { target = NPCName.Custom1 } });
Check(!PropertyDoors.CanPlayerOpen(transferDoor), "previous custom owner's key cannot open the next owner's property");
Player.Instance.worldInventory.inventory.items.Clear();
Player.Instance.worldInventory.inventory.items.Add(new Item { key = new() { target = NPCName.Custom2 } });
Check(PropertyDoors.CanPlayerOpen(transferDoor) && PropertyController.CanPlayerAccess(new(61, 60)), "current custom owner's physical key enables doors and sleep/build permissions");
Player.Instance.worldInventory.inventory.items.Clear();
var directPlayer = MapZone.Set(65, 65, "Rowan - Workshop"); Refresh();
Check(PropertyController.PlayerOwns(new(65, 65)), "manually naming tiles after the player also grants ownership");
Check(PropertyController.TransferProperty("Rowan - Workshop", "Hayden", false) == "Hayden - Workshop" && directPlayer.zoneName == "Hayden - Workshop", "dash transfers replace the owner without changing Workshop");
Check(PropertyController.TransferProperty("Shared Shop", "Hayden", false) == "Hayden - Shared Shop" && MapZone.GetPositionZoneName(new(50, 50)) == "Hayden - Shared Shop", "arbitrary shared property gains its recipient's prefix when transferred");
PropertyStore.SaveRule("Shared Atelier", new[] { "Hayden" }, playerOwned: true);
MapZone.Set(66, 65, "Shared Atelier - Front"); Refresh();
Check(PropertyController.PlayerOwns(new(66, 65)) && PropertyController.TryOwners(new(66, 65), out var mixedOwners) && mixedOwners.Single() == NPCName.Hayden, "the player can also be one of several tagged property owners");

Reject<ArgumentException>(() => PropertyController.TransferProperty(moved, "Missing NPC", false), "unknown transfer recipient is rejected before mutating the world");
Plugin.EnabledSetting.Value = false;
Reject<InvalidOperationException>(() => PropertyController.TransferProperty(moved, "Hayden", false), "disabled ownership cannot report a successful active transfer");
Plugin.EnabledSetting.Value = true;
// Inject a failure on the second tile to verify the whole operation is reversible.
bool failRename = true;
transferCommon.BeforeRename = name => { if (name.StartsWith("Hayden") && failRename) { failRename = false; throw new IOException("simulated tile failure"); } };
string[] rulesBeforeFailure = PropertyStore.Rules.Select(r => r.Name).ToArray();
Reject<IOException>(() => PropertyController.TransferProperty(moved, "Hayden", false), "tile rename failure is surfaced to the editor");
Check(transferFront.zoneName == "Other's tavern - Front" && transferCommon.zoneName == "Other's tavern - Comon" && PropertyStore.Rules.Select(r => r.Name).SequenceEqual(rulesBeforeFailure), "failed transfer restores already-renamed tiles and previous ownership metadata");
Check(transferDoor.owners.Single() == NPCName.Custom2 && transferBed.owner == NPCName.Custom2, "failed transfer retains the previous door and bed owners");
transferCommon.BeforeRename = null;

// Transferred native tiles cannot leak through an old rectangular plot either.
var orson = NPC(NPCName.Orson, "Orson");
var nativeTransferred = new GameObject().AddComponent<Plot>();
nativeTransferred.owners.Add(NPCName.Orson); nativeTransferred.bounds = new(70, 70, 0, 1, 1, 1);
MapZone.Set(70, 70, "Orson - Cabin");
var inheritedChair = Put<Pickupable>(70, 70); Refresh();
PropertyController.TransferProperty("Orson - Cabin", "Other", false);
Check(!PropertyController.HasProperty(NPCName.Orson) && PropertyController.HasPropertyOverrides(NPCName.Orson), "former native plot owner stays covered by transfer-aware lookup hooks");
Check(PropertyController.GetPositions(NPCName.Orson).Count == 0 && PropertyController.FindObjects(NPCName.Orson, _ => true).Count == 0, "native plot overlap does not return transferred tiles or furniture to the former owner");
PropertyController.UnlockObjects(NPCName.Orson);
Check(inheritedChair.owned, "former native owner's key unlock cannot release the new owner's furniture");
Check(PropertyController.FindPosition(NPCName.Orson, _ => true) == orson.transform.position, "a former owner with no remaining property gets a safe stationary lookup result");

// Knocks connect rooms of the same building, with no remote-property fallback.
for (int x = 100; x <= 125; x++) MapZone.Set(x, 100, "Local House - Front");
MapZone.Set(100, 101, "Local House - Bedroom");
MapZone.Set(100, 103, "Local House - Front");
MapZone.Set(1000, 1000, "Local House - Front");
var localDoor = Put<Door>(100, 100); localDoor.isLocked = true;
PropertyStore.SaveRule("Local House", new[] { "Hayden", "Mara Vell", "Other" });
var haydenExecutor = hayden.gameObject.AddComponent<NPCRoutineExecutor>();
var otherExecutor = other.gameObject.AddComponent<NPCRoutineExecutor>();
executor.routines.Clear(); executor.currentRoutine = new();
haydenExecutor.currentRoutine = new(); otherExecutor.currentRoutine = new();
hayden.transform.position = new(101, 100); mara.transform.position = new(100, 101); other.transform.position = new(100, 103);
Player.Instance.transform.position = new(99, 100);
Check(PropertyController.LocalDoorOccupants(localDoor, 12).ToHashSet().SetEquals(new[] { hayden, mara }), "knock crosses connected rooms but excludes nearby disconnected same-name tiles");
mara.transform.position = new(100, 103);
PropertyDoors.Knock(localDoor, false);
Check(haydenExecutor.Starts == 1 && executor.Starts == 0 && otherExecutor.Starts == 0, "only the eligible local owner starts answering");
Check(haydenExecutor.currentRoutine!.argument is RoutineArgument_AnswerDoor && haydenExecutor.currentRoutine.targetPosition == Player.Instance.transform.position && hayden.Memories.Last().Contains("knocking"), "local response reuses the native answer-door routine and memory at the actual caller's position");
PropertyDoors.Knock(localDoor, false);
Check(haydenExecutor.Starts == 1 && DialogBox.Instance.Text == "You've already knocked.", "repeated local knock does not restart an existing answer routine");
haydenExecutor.currentRoutine = new(); hayden.sleeping = true;
PropertyDoors.Knock(localDoor, false);
Check(haydenExecutor.Starts == 1 && DialogBox.Instance.Options.Any(o => o.Label == "Bang on the Door"), "normal knocking leaves a sleeping resident asleep and offers native banging");
DialogBox.Instance.Options.Single(o => o.Label == "Bang on the Door").Callback!();
Check(haydenExecutor.Starts == 2 && AudioPlayer.Instance.Sounds.Last() == "sound_interaction_door_bang", "banging can call a sleeping owner inside the same local zone");
hayden.sleeping = false; haydenExecutor.currentRoutine = new();
hayden.transform.position = new(113, 100);
Check(PropertyController.LocalDoorOccupants(localDoor, 12).Count == 0 && PropertyController.LocalDoorOccupants(localDoor, 24).SequenceEqual(new[] { hayden }), "normal knock and banging use bounded local hearing distances of 12 and 24 tiles");
hayden.transform.position = new(125, 100);
Check(PropertyController.LocalDoorOccupants(localDoor, 24).Count == 0, "even a connected property cannot summon an NPC beyond bang range");
hayden.transform.position = new(1000, 1000); mara.transform.position = new(101, 100);
haydenExecutor.currentRoutine = new() { argument = new RoutineArgument_AnswerDoor() }; executor.currentRoutine = new();
PropertyDoors.Knock(localDoor, false);
Check(executor.Starts == 1 && haydenExecutor.Starts == 2, "a distant owner's existing answer routine neither suppresses nor answers the local knock");
mara.transform.position = new(100, 101); executor.currentRoutine = new();
PropertyDoors.Knock(localDoor, true);
Check(executor.Starts == 2 && otherExecutor.Starts == 0, "banging reaches the connected bedroom and ignores the disconnected property");
mara.transform.position = new(100, 103); executor.currentRoutine = new();
other.transform.position = new(102, 100); other.gameObject.SetActive(false);
Check(PropertyController.LocalDoorOccupants(localDoor, 24).Count == 0, "inactive occupants cannot answer a knock");
other.gameObject.SetActive(true); otherExecutor.currentRoutine = null;
PropertyDoors.Knock(localDoor, false);
Check(otherExecutor.Starts == 0, "an uninitialized routine executor is skipped safely");
otherExecutor.currentRoutine = new();
PropertyDoors.ShowKnockDialog(localDoor);
Check(DialogBox.Instance.Options.Select(o => o.Label).SequenceEqual(new[] { "Leave", "Unlock", "Knock on the Door" }), "managed doors retain the native lock dialog choices");
DialogBox.Instance.Options.Single(o => o.Label == "Unlock").Callback!();
Check(localDoor.isLocked && DialogBox.Instance.Text == "You don't have the key.", "lock dialog cannot grant unauthorized player access");
Player.Instance.worldInventory.inventory.items.Add(new Item { key = new() { target = NPCName.Custom1 } });
PropertyDoors.ShowKnockDialog(localDoor); DialogBox.Instance.Options.Single(o => o.Label == "Unlock").Callback!();
Check(!localDoor.isLocked && localDoor.IsOpen, "any co-owner key unlocks and opens the shared door through its normal interaction");
Player.Instance.worldInventory.inventory.items.Clear(); localDoor.isLocked = true; localDoor.IsOpen = false;
localDoor.SetSpecialKey("Atelier Master Key");
Player.Instance.worldInventory.inventory.items.Add(new Item { name = "Atelier Master Key" });
Check(PropertyDoors.CanPlayerOpen(localDoor) && !PropertyController.CanPlayerAccess(new(100, 100)), "native door-specific keys retain door access without granting property ownership");
Player.Instance.worldInventory.inventory.items.Clear();
PropertyDoors.ShowKnockDialog(localDoor);
var staleKnock = DialogBox.Instance.Options.Single(o => o.Label == "Knock on the Door").Callback!;
Player.Instance.transform.position = new(90, 100); staleKnock();
Check(otherExecutor.Starts == 0 && DialogBox.Instance.Text == "Stand beside the door first.", "stale knock dialog cannot call an NPC after the player moves away");

// Execute the exported native OfferBed action, including its real confirmation
// and single-owner loop, with the additive notification hook connected.
foreach (var existingBed in Bed.beds) existingBed.remainingFreeForUseHours = 0;
WorldInfoManager.Instance.ownedPlots.Clear(); Player.Instance.worldInventory.inventory.items.Clear();
hayden.givenKeys = mara.givenKeys = other.givenKeys = false;
MapZone.Set(200, 200, "Three Owner House - Front");
MapZone.Set(201, 200, "Three Owner House - Bedroom");
MapZone.Set(202, 200, "Three Owner House - Loft");
MapZone.Set(203, 200, "Three Owner House - Private");
MapZone.Set(204, 200, "Other - Guesthouse");
MapZone.Set(205, 200, "Mara Vell - Annex");
MapZone.Set(206, 200, "Rowan - Cabin");
MapZone.Set(208, 200, "Mara Vell - Cottage");
MapZone.Set(209, 200, "Three Owner House - Storage");
var invitedFrontBed = Put<Bed>(200, 200); invitedFrontBed.owner = NPCName.Hayden;
var invitedBedroomBed = Put<Bed>(201, 200); invitedBedroomBed.owner = NPCName.Custom2;
var invitedLoftBed = Put<Bed>(202, 200);
var excludedPrivateBed = Put<Bed>(203, 200);
var excludedOtherBed = Put<Bed>(204, 200);
var transferredSleepBed = Put<Bed>(205, 200);
var playerSleepBed = Put<Bed>(206, 200);
var unlabeledSleepBed = Put<Bed>(207, 200);
var soleOwnerSleepBed = Put<Bed>(208, 200);
var inactiveSleepBed = Put<Bed>(209, 200); inactiveSleepBed.gameObject.SetActive(false);
var invitedDoor = Put<Door>(200, 200); invitedDoor.isLocked = true;
var invitedFurniture = Put<Pickupable>(201, 200);
PropertyStore.SaveRule("Three Owner House", new[] { "Hayden", "Mara Vell", "Other" });
PropertyStore.SaveRule("Three Owner House - Private", new[] { "Other" });
PropertyController.TransferProperty("Mara Vell - Annex", "Other", false);
Refresh();
Bed[] invitedBeds = { invitedFrontBed, invitedBedroomBed, invitedLoftBed };
NPCName[] internalOwners = invitedBeds.Select(b => b.owner).ToArray();
Check(internalOwners.All(n => n != NPCName.Custom1), "shared sleepover scenario has no bed whose internal owner is the inviting secondary co-owner");
mara.Pronouns.Possessive = "her";
int priorNotices = UpperNotificationUI.Instance.Notifications.Count;
await new NPCFunction_OfferBed { owner = mara }.Invoke();
Check(invitedBeds.All(b => b.remainingFreeForUseHours == 24), "native invitation from a secondary co-owner enables every bed across the shared property's rooms");
Check(invitedBeds.Select(b => b.owner).SequenceEqual(internalOwners), "shared invitations preserve each bed's existing internal owner");
Check(soleOwnerSleepBed.remainingFreeForUseHours == 24, "the same invitation still permits the inviter's solely owned property");
Check(excludedPrivateBed.remainingFreeForUseHours == 0 && excludedOtherBed.remainingFreeForUseHours == 0, "invitations exclude another co-owner's separate property and explicitly reassigned rooms");
Check(transferredSleepBed.remainingFreeForUseHours == 0, "former owner's new invitation does not cover property already transferred away");
Check(playerSleepBed.remainingFreeForUseHours == 0 && unlabeledSleepBed.remainingFreeForUseHours == 0 && inactiveSleepBed.remainingFreeForUseHours == 0, "sleepover extension excludes player-only, unlabeled, and inactive beds");
Check(invitedDoor.isLocked && !PropertyDoors.CanPlayerOpen(invitedDoor) && invitedFurniture.owned && !PropertyController.CanPlayerAccess(new(200, 200)), "overnight permission does not unlock doors, furniture, or building rights");
Check(WorldInfoManager.Instance.ownedPlots.Count == 0 && !mara.givenKeys && Player.Instance.worldInventory.inventory.items.Count == 0, "sleepovers grant no key, permanent plot flag, or property title");
Check(UpperNotificationUI.Instance.Notifications.Count == priorNotices + 1 && UpperNotificationUI.Instance.Notifications.Last() == "Mara Vell allows you to sleep at her place for tonight.", "native pronoun-aware confirmation appears once without an extra plugin notification");
foreach (var coOwner in new[] { hayden, mara, other })
{
    foreach (var invitedBed in invitedBeds) invitedBed.remainingFreeForUseHours = 0;
    await new NPCFunction_OfferBed { owner = coOwner }.Invoke();
    Check(invitedBeds.All(b => b.remainingFreeForUseHours == 24), coOwner.GetFinalName() + " can independently invite the player to every shared bed");
}
invitedFrontBed.remainingFreeForUseHours = 72;
await new NPCFunction_OfferBed { owner = mara }.Invoke();
Check(invitedFrontBed.remainingFreeForUseHours == 72, "extending to a shared bed does not shorten a longer existing permission");
invitedFrontBed.remainingFreeForUseHours = 7; Refresh();
Check(invitedFrontBed.remainingFreeForUseHours == 7, "ownership rescans do not renew the overnight timer");
var restoreSleepBed = PropertyController.BeforeSerialize(invitedFrontBed);
Check(invitedFrontBed.remainingFreeForUseHours == 7, "saving derived ownership leaves the actual remaining invitation hours available to the native serializer");
restoreSleepBed.Restore();
Check(invitedFrontBed.remainingFreeForUseHours == 7 && invitedFrontBed.owner == NPCName.Hayden, "restoring runtime ownership after save preserves the overnight countdown");
invitedFrontBed.remainingFreeForUseHours = 0; Refresh();
Check(invitedFrontBed.remainingFreeForUseHours == 0 && !PropertyController.CanPlayerAccess(new(200, 200)), "expired sleep permission is not recreated as permanent access");
foreach (string unrelated in new[] { "You can sleep here tonight.", "Mara Vell - House", "Other allows you to sleep at her place for tonight.", "Mara Vell allows you to sleep at her place for tonight. Maybe.", "Someone allows you to sleep at her place for tonight." })
    Check(PropertySleepovers.OnNativeNotification(unrelated) == 0 && invitedFrontBed.remainingFreeForUseHours == 0, "unrelated text cannot create an invitation: " + unrelated);
other.finalName = "Mara Vell"; other.Pronouns.Possessive = "her";
Check(PropertySleepovers.OnNativeNotification("Mara Vell allows you to sleep at her place for tonight.") == 0 && invitedFrontBed.remainingFreeForUseHours == 0, "ambiguous confirmation names never select an arbitrary inviting NPC");
other.finalName = "Other"; other.Pronouns.Possessive = "their";
Plugin.EnabledSetting.Value = false; soleOwnerSleepBed.remainingFreeForUseHours = 0;
await new NPCFunction_OfferBed { owner = mara }.Invoke();
Check(invitedFrontBed.remainingFreeForUseHours == 0 && soleOwnerSleepBed.remainingFreeForUseHours == 24, "disabled plugin leaves the native single-owner invitation behavior working");
Plugin.EnabledSetting.Value = true; SerializationManager.loadingSave = true;
Check(PropertySleepovers.OnNativeNotification("Mara Vell allows you to sleep at her place for tonight.") == 0 && invitedFrontBed.remainingFreeForUseHours == 0, "world loading cannot apply a new shared invitation");
SerializationManager.loadingSave = false;

// Floor-name validation is extended only for the native construction prompt.
Predicate<string> nativeAreaValidation = value => value.All(c => char.IsLetter(c) || c == ' ' || c == '\'');
var namingFloor = Put<GrassTileHandler>(-90, -90);
Action<string> submitFloorName = namingFloor.SubmitName;
var floorValidation = nativeAreaValidation;
PropertyNameInput.ExtendFloorValidation("Enter Area Name", ref floorValidation, submitFloorName);
Check(!floorValidation(null!), "a missing floor input is rejected before invoking the native character predicate");
Check(!nativeAreaValidation("Hayden - Garage") && floorValidation("Hayden - Garage"), "floor construction accepts an owner/property dash rejected by the native dialog");
foreach (string areaName in new[] { "Fish's abode", "Fish's Abode - House", "Fish’s Abode – House", "Fish’s Abode — House", "Anne-Marie - House" })
    Check(floorValidation(areaName), "floor naming accepts " + areaName);
foreach (string invalidArea in new[] { "Fish@House", "Fish\nHouse", "Fish123", "<b>Fish</b>" })
    Check(!floorValidation(invalidArea), "floor naming retains native rejection for " + invalidArea.Replace("\n", "\\n"));
submitFloorName("Fish's Abode - House");
Check(namingFloor.SubmittedName == "Fish's Abode - House", "validation leaves the submitted property label and callback unchanged");
var otherPromptValidation = nativeAreaValidation;
PropertyNameInput.ExtendFloorValidation("Enter Item Name", ref otherPromptValidation, submitFloorName);
Check(ReferenceEquals(otherPromptValidation, nativeAreaValidation), "unrelated text prompts keep their original validator");
PropertyNameInput.ExtendFloorValidation("Enter Area Name", ref otherPromptValidation, _ => { });
Check(ReferenceEquals(otherPromptValidation, nativeAreaValidation), "an identically labeled dialog from another caller keeps its original validator");
Plugin.EnabledSetting.Value = false;
PropertyNameInput.ExtendFloorValidation("Enter Area Name", ref otherPromptValidation, submitFloorName);
Check(ReferenceEquals(otherPromptValidation, nativeAreaValidation), "disabling the plugin restores native floor-name validation");
Plugin.EnabledSetting.Value = true;

var fish = NPC(NPCName.Custom3, "Fish");
MapZone.Set(300, 300, "Fish's Abode");
MapZone.Set(301, 300, "Fish's Abode - House");
Refresh();
Check(PropertyController.TryOwner(new(300, 300), out var fishOwner) && fishOwner == NPCName.Custom3 &&
    PropertyController.TryOwner(new(301, 300), out var fishRoomOwner) && fishRoomOwner == NPCName.Custom3,
    "Fish's Abode and Fish's Abode - House resolve from the actual registered MapZone.zoneName");
Check(PropertyController.KnownProperties().Any(r => r.Name == "Fish's Abode" && r.Owners.Contains("Fish")), "Fish's registered property appears in the detected property list");
var inspectorZone = Put<MapZone>(302, 300);
inspectorZone.zoneName = "Fish's Abode - Guest Room";
Refresh();
Check(!PropertyController.TryOwners(new(302, 300), out _), "test reproduces an inspector edit absent from the native map-zone registry");
string scanResult = PropertyController.Rescan();
Check(PropertyController.TryOwner(new(302, 300), out var recoveredOwner) && recoveredOwner == NPCName.Custom3 &&
    MapZone.GetPositionZoneName(new(302, 300)) == inspectorZone.zoneName, "explicit rescan restores an inspector-edited zone's native registration and NPC ownership");
Check(scanResult.Contains("recovered 1 unregistered") && PropertyController.Summary().Contains("recovered 1 unregistered"), "rescan report persists when the overview refreshes");
var unknownZone = Put<MapZone>(303, 300); unknownZone.zoneName = "Missing Resident's Abode";
PropertyController.Rescan();
Check(PropertyController.KnownProperties().Any(r => r.Name == unknownZone.zoneName && r.Owners.Count == 0) &&
    !PropertyController.TryOwners(new(303, 300), out _), "detected zones with unmatched NPC names stay visible without receiving guessed ownership");
Check(PropertyController.PropertyStatus(unknownZone.zoneName).Contains("No loaded NPC or player name matches"), "selecting an unmatched property explains why automatic ownership failed");
PropertyStore.SaveRule(unknownZone.zoneName, new[] { "Fish" });
Check(PropertyController.TryOwner(new(303, 300), out var mappedFish) && mappedFish == NPCName.Custom3 &&
    PropertyController.PropertyStatus(unknownZone.zoneName) == "", "an unmatched detected zone can be assigned to Fish through an explicit mapping");
var inactiveZone = Put<MapZone>(304, 300); inactiveZone.zoneName = "Fish's Abode - Inactive"; inactiveZone.gameObject.SetActive(false);
PropertyController.Rescan();
Check(MapZone.GetPositionZoneName(new(304, 300)) == "Outside", "rescan does not register inactive templates or pooled tiles");
var overlappingZone = Put<MapZone>(300, 300); overlappingZone.zoneName = "Other - Overlap";
PropertyController.Rescan();
Check(MapZone.GetPositionZoneName(new(300, 300)) == "Fish's Abode", "rescan does not overwrite another active zone registered at the same tile");

// Vanilla labels preserve native object permissions; a constructed extension remains eligible.
var gareth = NPC(NPCName.Gareth, "Gareth");
var nativePublicZone = MapZone.Set(400, 400, "Gareth's Tavern - Common Room");
nativePublicZone.gameObject.AddComponent<GrassTileHandler>(); // Vanilla floors have this too.
MapZone.Set(401, 400, "Gareth's Tavern - Gareth's Bedroom");
MapZone.Set(402, 400, "Gareth's Tavern - Large Guest Room");
var publicDoor = Put<Door>(400, 400);
var privateDoor = Put<Door>(401, 400); privateDoor.owners.Add(NPCName.Gareth);
var guestDoor = Put<Door>(402, 400); guestDoor.SetSpecialKey("Guest Room Key"); guestDoor.isLocked = true;
var nativeGuestBed = Put<Bed>(402, 400); nativeGuestBed.owner = NPCName.None;
var nativeChair = Put<Pickupable>(400, 400); nativeChair.owned = false;
var nativeStock = Put<WorldItem>(400, 400); nativeStock.owned = true;
var tavernPlot = new GameObject().AddComponent<Plot>();
tavernPlot.owners.Add(NPCName.Gareth); tavernPlot.bounds = new BoundsInt(400, 400, 0, 3, 1, 1);
Refresh();
Check(!PropertyController.TryOwners(new(400, 400), out _) && !PropertyController.HasPropertyOverrides(NPCName.Gareth), "vanilla tavern labels fall through to native ownership and plot functions");
Check(publicDoor.owners.Count == 0 && privateDoor.owners.SequenceEqual(new[] { NPCName.Gareth }) && guestDoor.owners.Count == 0,
    "public, private, and rented vanilla doors retain their distinct original owner lists");
Check(nativeGuestBed.owner == NPCName.None && !nativeChair.owned && nativeStock.owned, "vanilla rental beds and public furniture retain native ownership");
Check(!publicDoor.TryLock(gareth.gameObject) && privateDoor.TryLock(gareth.gameObject), "native ownership-based locking cannot claim the tavern's public door but still locks Gareth's private door");
Check(!PropertyDoors.CanPlayerOpen(publicDoor) && !PropertyDoors.MayUnlock(publicDoor, gareth.gameObject), "managed door permission checks do not grant new rights on vanilla public doors");
Check(PropertyController.PropertyStatus(nativePublicZone.zoneName).Contains("Vanilla property") &&
    PropertyController.KnownProperties().Any(r => r.Name == nativePublicZone.zoneName), "preserved vanilla zones remain discoverable with an explicit preservation status");
Check(PropertyController.Rescan().Contains("vanilla zone name(s) preserved") && publicDoor.owners.Count == 0, "rescanning reports preservation and does not take over vanilla public doors");
foreach (string vanilla in new[] { "Hayden's House", "Hayden's Bakery", "Aldric's Store", "Rosalyn's Shop", "Orson's Hunting Cabin", "Acacia's Den", "Celandine's and Oriana's Home", "Abandoned Shed", "Guild Hall", "Redmere House", "Jail", "Bathhouse", "Watchtower", "Dungeon" })
    Check(VanillaProperties.Contains(vanilla + " - Room"), "preserves vanilla property and its subareas: " + vanilla);
Check(VanillaProperties.Contains("  GARETH’S   TAVERN — Common Room "), "vanilla preservation normalizes capitalization, whitespace, and typographic punctuation");
Check(!VanillaProperties.Contains("Gareth's Tavern Annex") && !VanillaProperties.Contains("Gareth - Garage") && !VanillaProperties.Contains("Fish's abode"),
    "native label protection does not swallow new property names or Fish's original label");
MapZone.Set(405, 400, "Gareth - Garage");
var newGarethDoor = Put<Door>(405, 400);
Refresh();
Check(newGarethDoor.TryLock(gareth.gameObject) && newGarethDoor.owners.SequenceEqual(new[] { NPCName.Gareth }) && publicDoor.owners.Count == 0,
    "Gareth can lock his new garage without acquiring public tavern doors");
Check(PropertyController.GetPositions(NPCName.Gareth).Contains(new(405, 400)) && PropertyController.GetPositions(NPCName.Gareth).Contains(new(400, 400)) &&
    tavernPlot.bounds.xMax == 403 && tavernPlot.owners.SequenceEqual(new[] { NPCName.Gareth }), "new property supplements native plot searches without altering the original plot");

// An earlier mod version could save a locked public door while restoring its original empty owner list.
publicDoor.isLocked = true;
MapZone.Set(406, 400, "Gareth's Tavern - Closed Wing");
var inactivePublicDoor = Put<Door>(406, 400); inactivePublicDoor.isLocked = true; inactivePublicDoor.gameObject.SetActive(false);
Check(PropertyDoors.RepairableVanillaDoors().SequenceEqual(new[] { publicDoor }) && publicDoor.isLocked,
    "repair preview identifies only the ownerless keyless vanilla door and does not unlock it automatically");
Check(PropertyDoors.RepairVanillaDoors() == 1 && !publicDoor.isLocked && privateDoor.isLocked && guestDoor.isLocked && newGarethDoor.isLocked && inactivePublicDoor.isLocked,
    "explicit repair leaves private, item-key, custom-property, and inactive doors locked");
Check(PropertyDoors.RepairVanillaDoors() == 0, "repeating public-door repair has no additional effect");
SerializationManager.loadingSave = true; publicDoor.isLocked = true;
Check(PropertyDoors.RepairVanillaDoors() == 0 && publicDoor.isLocked, "public-door repair cannot run while loading a save");
SerializationManager.loadingSave = false;

PropertyStore.SaveRule("Gareth's Tavern - Common Room", new[] { "Fish" });
Check(publicDoor.owners.SequenceEqual(new[] { NPCName.Custom3 }) && PropertyController.PropertyStatus(nativePublicZone.zoneName) == "" &&
    privateDoor.owners.SequenceEqual(new[] { NPCName.Gareth }), "an explicit vanilla-room assignment overrides preservation only for that room");
publicDoor.owners.Clear(); // Also exclude a mapping whose object ownership has not synchronized yet.
Plugin.EnabledSetting.Value = false;
Check(!PropertyDoors.RepairableVanillaDoors().Contains(publicDoor), "repair excludes explicitly mapped vanilla names even while named ownership is disabled");
Plugin.EnabledSetting.Value = true;
PropertyStore.DeleteRule("Gareth's Tavern - Common Room");
Check(publicDoor.owners.Count == 0 && !PropertyController.TryOwners(new(400, 400), out _) && nativeGuestBed.owner == NPCName.None,
    "removing an explicit vanilla assignment restores native door and bed behavior");
string acquiredTavern = PropertyController.TransferProperty("Gareth's Tavern", "", true);
Check(acquiredTavern == "Rowan's Tavern" && PropertyController.PlayerOwns(new(400, 400)) && PropertyController.PlayerOwns(new(401, 400)),
    "the player can deliberately acquire and rename a preserved vanilla property");
Check(PropertyController.CanPlayerAccess(new(402, 400)) && privateDoor.owners.Count == 0,
    "deliberate vanilla transfer grants player access and updates the transferred doors");
string restoredTavern = PropertyController.TransferProperty(acquiredTavern, "Gareth", false);
Check(restoredTavern == "Gareth's Tavern" && PropertyController.TryOwner(new(400, 400), out var restoredOwner) && restoredOwner == NPCName.Gareth,
    "an explicit transfer back to a protected vanilla name remains authoritative");
PropertyStore.DeleteRule(restoredTavern);
Check(publicDoor.owners.Count == 0 && privateDoor.owners.SequenceEqual(new[] { NPCName.Gareth }) && nativeGuestBed.owner == NPCName.None,
    "removing the transfer mapping restores the original distinct vanilla object owners");

PropertyRectangleChecks.Run(Check);
for (int y = 600; y < 603; y++)
    for (int x = 600; x < 604; x++) MapZone.Set(x, y, x < 602 ? "Fish - Compact House - Front" : "Fish - Compact House - Back");
Refresh();
var compactPlots = Plot.allPlots.Where(p => p.bounds.xMin >= 600 && p.bounds.xMin < 604 && p.bounds.yMin >= 600 && p.bounds.yMin < 603).ToArray();
Check(compactPlots.Length == 1 && compactPlots[0].bounds.xMax == 604 && compactPlots[0].bounds.yMax == 603 && compactPlots[0].owners.SequenceEqual(new[] { NPCName.Custom3 }),
    "controller merges same-owner rows and room labels into one property rectangle");
MapZone.Set(601, 601, "Outside"); Refresh();
Check(!Plot.allPlots.Any(p => p.bounds.Contains(new Vector3Int(601, 601, 0))) && PropertyController.TryOwner(new(602, 601), out var compactOwner) && compactOwner == NPCName.Custom3,
    "removing an interior property tile rebuilds boxes around the unowned hole");
MapZone.Set(601, 601, "Fish - Compact House - Front"); Refresh();
Check(Plot.allPlots.Count(p => p.bounds.xMin >= 600 && p.bounds.xMin < 604 && p.bounds.yMin >= 600 && p.bounds.yMin < 603) == 1,
    "filling the hole compacts the property back to one rectangle");
PropertyStore.SaveRule("Compact solo", new[] { "Fish" });
PropertyStore.SaveRule("Compact shared", new[] { "Fish", "Other" });
PropertyStore.SaveRule("Compact player", new[] { "Fish" }, playerOwned: true);
for (int y = 600; y < 602; y++)
    for (int x = 610; x < 616; x++) MapZone.Set(x, y, x < 612 ? "Compact solo" : x < 614 ? "Compact shared" : "Compact player");
Refresh();
var distinctAccessPlots = Plot.allPlots.Where(p => p.bounds.xMin >= 610 && p.bounds.xMin < 616 && p.bounds.yMin >= 600 && p.bounds.yMin < 602).ToArray();
Check(distinctAccessPlots.Length == 3 && distinctAccessPlots.All(p => p.bounds.xMax - p.bounds.xMin == 2 && p.bounds.yMax - p.bounds.yMin == 2),
    "adjacent solo, co-owned, and player-shared properties compact separately");
Check(distinctAccessPlots.Single(p => p.bounds.xMin == 612).owners.ToHashSet().SetEquals(new[] { NPCName.Custom2, NPCName.Custom3 }) &&
    !PropertyController.PlayerOwns(new(610, 600)) && PropertyController.PlayerOwns(new(614, 600)),
    "compaction preserves the complete owner set and player-access boundary");
Check(Plot.allPlots.Contains(oldPlot) && oldPlot.bounds.xMin == -5 && oldPlot.bounds.xMax == -3 && oldPlot.bounds.yMin == -5 && oldPlot.bounds.yMax == -3,
    "compacting generated plots never rewrites a native plot's bounds");

GlobalPropertyChecks.Run(Check);
PublicPropertyChecks.Run(Check);
ConnectedKnockChecks.Run(Check);
AuditChecks.Run(Check);

// Verify compatibility against the installed game's metadata; no Unity process is launched.
string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../.."));
using var native = AssemblyDefinition.ReadAssembly(Path.Combine(root, "Silverpine_Data", "Managed", "Assembly-CSharp.dll"));
TypeDefinition Native(string name) => native.MainModule.Types.Single(t => t.Name == name);
foreach (var pair in new Dictionary<string, string[]>
{
    ["ActionQueue"] = new[] { "Update" }, ["WorldInfoManager"] = new[] { "Start", "IsOnPlayerOwnedPlot", "IsOnPlot", "UnlockPlot", "GetPlotPredicateGameObjects", "GetPlotPredicatePosition" },
    ["MapZone"] = new[] { "Start", "OnDestroy", "SetZoneName", "RenameZone", "Deserialize" },
    ["SerializationManager"] = new[] { "Load" }, ["Door"] = new[] { "TryLock", "TryUnlock", "OnInteract", "Open", "DisplayKnockDialog", "OnSteppedOn", "Serialize", "Deserialize" },
    ["Bed"] = new[] { "OnInteract", "Serialize", "Deserialize" }, ["Pickupable"] = new[] { "Serialize", "Deserialize" }, ["WorldItem"] = new[] { "Awake", "Serialize", "Deserialize" },
    ["UpperNotificationUI"] = new[] { "OneOff" }, ["TextInputUI"] = new[] { "Open" }
})
    Check(pair.Value.All(name => Native(pair.Key).Methods.Count(m => m.Name == name) == 1), "installed game exposes unambiguous patch targets for " + pair.Key);
Check(Native("MapZone").Fields.Any(f => f.Name == "registered" && f.IsStatic), "native map-zone registry is available");
Check(Native("Turfs").Methods.Any(m => m.Name == "TryGetTurfGameObjects" && m.Parameters.Count == 2 && m.Parameters[1].IsOut) &&
    Native("Inventory").Fields.Any(f => f.Name == "items" && f.IsPublic), "the installed game exposes the turf and inventory collections used by batch refresh");
Check(Native("TextInputUI").Methods.Single(m => m.Name == "Open").Parameters.Select(p => p.Name).SequenceEqual(new[] { "labelText", "validateCallback", "submitCallback", "allowClosing" }), "native text-input arguments support the scoped floor-validator patch");
Check(Native("GrassTileHandler").Methods.Any(m => m.HasBody && m.Body.Instructions.Any(i => i.Operand is MethodReference call && call.Name == "SetZoneName")), "native area submission is an instance callback on GrassTileHandler");
Check(Native("Door").Fields.Any(f => f.Name == "keyItem" && f.FieldType.FullName == "System.String"), "native named-key field remains compatible with managed doors");
Check(Native("PathfindingEntity").Fields.Any(f => f.Name == "path" && f.FieldType.FullName == "System.Collections.Generic.Queue`1<Direction>") &&
    Native("PathfindingEntity").Methods.Any(m => m.Name == "GetTargetPosition" && m.IsPublic),
    "the installed pathfinder exposes the current destination and queued step for a visitor crossing an interior door");
Check(new[] { "Serialize", "Deserialize" }.All(name => Native("NPCRoutine").Methods.Single(m => m.Name == name)
    .Body.Instructions.Any(i => Equals(i.Operand, "id"))), "the game saves and restores the native routine ID identifying the knocked entrance");
Check(Native("Door").Methods.Single(m => m.Name == "TryLock").Body.Instructions.Any(i => i.Operand is FieldReference f && f.Name == "owners") &&
    Native("RoutineArgument_LockAllDoors").Methods.Single(m => m.Name == "OnArrivedAtInitialRoutineTargetPosition").Body.Instructions.Any(i => i.Operand is MethodReference m && m.Name == "TryLock"),
    "native bulk locking uses the door owner list preserved by the regression scenario");
Check(Native("PathfindingEntity").Methods.Where(m => m.HasBody).Concat(Native("PathfindingEntity").NestedTypes.SelectMany(t => t.Methods).Where(m => m.HasBody))
    .Any(m => m.Body.Instructions.Any(i => i.Operand is MethodReference call && call.DeclaringType.Name == "Door" && call.Name == "TryLock")),
    "native pathing door locks use the same TryLock entry point as arrival locks");
Check(Native("RoutineArgument_SeekPlayerAndTalk").Fields.Any(f => f.Name == "confrontation") && Native("NPCRoutineExecutor").Methods.Any(m => m.Name == "GetCurrentAndPreOverrideRoutines"), "native active-event metadata supports duplicate prevention");
Check(Native("Confrontation_GiveKeys").Methods.Single(m => m.Name == "OnBeforeDialogBegins").Body.Instructions.Any(i => i.Operand is MethodReference m && m.Name == "UnlockPlot"), "native key-giving event still calls plot unlock");
Check(Native("Bed").Methods.Single(m => m.Name == "OnInteract").Body.Instructions.Any(i => i.Operand is FieldReference f && f.Name == "remainingFreeForUseHours"), "native bed interaction supports temporary invitation access");
var nativeOffer = Native("NPCFunction_OfferBed").NestedTypes.SelectMany(t => t.Methods).Single(m => m.Name == "MoveNext").Body.Instructions;
int nativeNoticeIndex = nativeOffer.ToList().FindIndex(i => i.Operand is MethodReference m && m.DeclaringType.Name == "UpperNotificationUI" && m.Name == "OneOff");
int nativeAllowanceIndex = nativeOffer.ToList().FindIndex(i => i.OpCode.Code == Mono.Cecil.Cil.Code.Stfld && i.Operand is FieldReference f && f.Name == "remainingFreeForUseHours");
Check(nativeNoticeIndex >= 0 && nativeAllowanceIndex > nativeNoticeIndex && nativeOffer.Any(i => Equals(i.Operand, " allows you to sleep at ")) && nativeOffer.Any(i => Equals(i.Operand, " place for tonight.")), "installed sleepover action emits the exact native confirmation before applying its bed allowance");
Check(nativeOffer[nativeAllowanceIndex - 1].OpCode.Code is Mono.Cecil.Cil.Code.Ldc_I4_S or Mono.Cecil.Cil.Code.Ldc_I4 && Convert.ToInt32(nativeOffer[nativeAllowanceIndex - 1].Operand) == 24, "installed game uses the same 24-hour sleepover allowance");
Check(new[] { "Serialize", "Deserialize" }.All(name => Native("Bed").Methods.Single(m => m.Name == name).Body.Instructions.Any(i => Equals(i.Operand, "remainingFreeForUseHours"))), "native bed save/load persists the invitation timer used by shared sleepovers");
var nativeHourlyBed = Native("Bed").Methods.Single(m => m.Name == "OnNewHour").Body.Instructions;
Check(nativeHourlyBed.Any(i => i.OpCode.Code == Mono.Cecil.Cil.Code.Sub) && nativeHourlyBed.Any(i => i.OpCode.Code == Mono.Cecil.Cil.Code.Stfld && i.Operand is FieldReference f && f.Name == "remainingFreeForUseHours"), "native hourly bed update decrements the shared invitation timer");
using var plugin = AssemblyDefinition.ReadAssembly(Path.Combine(root, "Plugin Development", "NamedNPCProperty", "bin", "Release", "netstandard2.1", "NamedNPCProperty.dll"));
var forbidden = new[] { "NeuralNPC", "WalkUpManager", "NPCRoutine", "Confrontation_GiveKeys" };
var patchTargets = plugin.MainModule.Types.SelectMany(t => t.CustomAttributes).Where(a => a.AttributeType.Name == "HarmonyPatch")
    .SelectMany(a => a.ConstructorArguments).Where(a => a.Value is TypeReference).Select(a => ((TypeReference)a.Value).Name).ToArray();
Check(patchTargets.All(t => !t.StartsWith("NPCFunction") && !forbidden.Contains(t)), "compiled plugin does not patch base NPC functions, routines, key-giving event, or NPC key scheduler");
var pluginType = plugin.MainModule.Types.Single(t => t.Name == "Plugin");
Check(plugin.MainModule.Types.Single(t => t.Name == "WorldItemSpawnPatch").Methods.Single(m => m.Name == "Postfix").Body.Instructions.Any(i =>
    i.Operand is MethodReference m && m.Name == "TrackItem"), "new world items enter the tracked set through the compiled Awake hook");
Check(plugin.MainModule.Types.Single(t => t.Name == "SaveOwnershipPatch").Methods.Single(m => m.Name == "Finalizer").Body.Instructions.Any(i =>
    i.Operand is MethodReference m && m.Name == "Restore"), "the compiled save finalizer restores runtime ownership even if serialization throws");
Check(pluginType.CustomAttributes.Any(a => a.AttributeType.Name == "BepInDependency" && a.ConstructorArguments.Any(v => Equals(v.Value, "Saelac.Silverpine.ModdingTools"))), "plugin declares the documented Modding Tools hard dependency");
var awakeCalls = pluginType.Methods.Single(m => m.Name == "Awake").Body.Instructions.Select(i => i.Operand).OfType<MethodReference>().ToArray();
Check(awakeCalls.Any(m => m.Name == "RegisterSession" && m.DeclaringType.Name == "ModdingToolsMenu") && awakeCalls.Any(m => m.Name == "RegisterSession" && m.DeclaringType.Name == "InventoryModTools"), "Awake registers main-menu and inventory sessions through the framework");
Check(awakeCalls.Any(m => m.Name == "Initialize" && m.DeclaringType.Name == "GlobalProperties") && awakeCalls.Any(m => m.Name == "get_ConfigPath" && m.DeclaringType.Name == "Paths"),
    "global JSON initializes once from BepInEx config during bootstrap");
using var serialization = AssemblyDefinition.ReadAssembly(Path.Combine(root, "Silverpine_Data", "Managed", "System.Runtime.Serialization.dll"));
Check(serialization.MainModule.Types.Any(t => t.FullName == "System.Runtime.Serialization.Json.DataContractJsonSerializer") &&
    serialization.MainModule.Types.Single(t => t.FullName == "System.Runtime.Serialization.Json.JsonReaderWriterFactory").Methods.Any(m => m.Name == "CreateJsonWriter" && m.Parameters.Count == 5),
    "installed Unity runtime supplies the JSON serializer and indented writer without another mod dependency");
var editorCalls = plugin.MainModule.Types.Single(t => t.Name == "PropertyWindow").Methods.Single(m => m.Name == "DrawEditor").Body.Instructions.Select(i => i.Operand).OfType<MethodReference>().ToArray();
Check(new[] { "GlobalProperties", "PropertyStore" }.All(t => editorCalls.Any(m => m.DeclaringType.Name == t && m.Name == "SaveRule") && editorCalls.Any(m => m.DeclaringType.Name == t && m.Name == "DeleteRule")),
    "property editor connects save and remove actions to both ownership scopes");
Check(pluginType.Methods.Where(m => m.Name is "OnDestroy" or "OnDisable").All(m => m.Body.Instructions.Select(i => i.Operand).OfType<MethodReference>().All(c => !c.Name.StartsWith("Unpatch") && !c.Name.StartsWith("remove_") && c.Name != "Reset")), "bootstrap host destruction does not remove persistent hooks, patches, or property state");
Check(plugin.MainModule.Types.Single(t => t.Name == "PropertyWindow").BaseType.Name == "ModToolBehaviour", "temporary window delegates session lifecycle to ModToolBehaviour");
Check(plugin.MainModule.Types.Single(t => t.Name == "PublicDoorLockPatch").Methods.Single(m => m.Name == "Prefix").Body.Instructions.Any(i =>
    i.Operand is MethodReference m && m.DeclaringType.Name == "PropertyDoors" && m.Name == "AllowLock"), "compiled public-door patch prevents native lock attempts through the tested policy");
Check(plugin.MainModule.Types.Single(t => t.Name == "OwnedDoorEntryPatch").Methods.Single(m => m.Name == "Prefix").Body.Instructions.Any(i =>
    i.Operand is MethodReference m && m.DeclaringType.Name == "PropertyController" && m.Name == "IsPublic"), "public door entry skips private-space accusations");
Check(plugin.MainModule.Types.Single(t => t.Name == "PropertyStore").Methods.Single(m => m.Name == "Register").Body.Instructions.Any(i =>
    i.Operand is MethodReference m && m.DeclaringType.Name == "SerializablePrefabs" && m.Name == "Register"), "compiled persistence uses the documented Modding Tools prefab API");
Check(plugin.MainModule.Types.Single(t => t.Name == "PropertyDoors").Methods.Single(m => m.Name == "Knock").Body.Instructions.Any(i =>
    i.Operand is MethodReference m && m.DeclaringType.Name == "RoutineArgument_AnswerDoor" && m.Name == ".ctor"), "compiled knock handler constructs the game's existing answer-door argument");
Check(plugin.MainModule.Types.Single(t => t.Name == "OwnedDoorOpenPatch").Methods.Single(m => m.Name == "Finalizer").Body.Instructions.Any(i =>
    i.Operand is MethodReference m && m.DeclaringType.Name == "PropertyDoors" && m.Name == "AfterOpen"), "the compiled door finalizer restores temporary visitor locks on every exit");
Check(new[] { "BedPermissionPatch", "PlayerPropertyPatch", "OwnedDoorEntryPatch" }.All(t => plugin.MainModule.Types.Single(p => p.Name == t).Methods
    .Where(m => m.HasBody).SelectMany(m => m.Body.Instructions).Any(i => i.Operand is MethodReference m && m.Name == "CanPlayerAccess")), "bed, build, and door-entry patches share transfer-aware player permissions");
Check(new[] { "UnlockPropertyPatch", "PropertyObjectsPatch", "PropertyPositionPatch" }.All(t => plugin.MainModule.Types.Single(p => p.Name == t).Methods
    .Where(m => m.HasBody).SelectMany(m => m.Body.Instructions).Any(i => i.Operand is MethodReference m && m.Name == "HasPropertyOverrides")), "native plot unlocks and searches retain filtering for former owners after full transfers");
Check(plugin.MainModule.Types.Single(t => t.Name == "SharedSleepoverPatch").Methods.Single(m => m.Name == "Postfix").Body.Instructions.Any(i =>
    i.Operand is MethodReference m && m.DeclaringType.Name == "PropertySleepovers" && m.Name == "OnNativeNotification"), "compiled notification postfix connects native invitations to shared-bed permission");
Check(plugin.MainModule.Types.Single(t => t.Name == "FloorNameInputPatch").Methods.Single(m => m.Name == "Prefix").Body.Instructions.Any(i =>
    i.Operand is MethodReference m && m.Name == "ExtendFloorValidation"), "compiled input patch enables dashes in the native floor-name prompt");
Check(plugin.MainModule.Types.Single(t => t.Name == "PropertyWindow").Methods.Single(m => m.Name == "DrawOverview").Body.Instructions.Any(i =>
    i.Operand is MethodReference m && m.Name == "Rescan"), "the overview rescan button performs native-zone registration recovery");
Console.WriteLine($"All {passed} checks passed.");
}
catch (Exception ex)
{
    // Report failures without launching Windows Error Reporting crash dialogs.
    Console.Error.WriteLine(ex);
    Environment.ExitCode = 1;
}
