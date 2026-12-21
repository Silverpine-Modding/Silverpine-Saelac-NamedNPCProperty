# Named NPC Property 1.4.0

[Download the latest release](https://github.com/Silverpine-Modding/Silverpine-Saelac-NamedNPCProperty/releases/latest)

BepInEx plugin for Silverpine 1.7.3. Assign NPC property using tile zone names,
or create a custom property name and select multiple owners through Modding Tools.
Transfer property by replacing the owner name on its tiles, with immediate
updates to NPC or player access. Any NPC inside a connected property can answer a knock, including visitors in other rooms.
Overnight invitations from any co-owner cover the shared property's beds.
Keep ownership in one save, or define global family mappings shared across saves.
Mark selected properties public to keep their doors unlocked while retaining NPC ownership.

## Requirements and installation

- Silverpine 1.7.3 and BepInEx 5.
- [Modding Tools 1.10.0 or newer](https://github.com/Silverpine-Modding/Silverpine-Saelac-Modding-Tools/releases). Built against 1.15.1.
- Close Silverpine and extract the release ZIP's `NamedNPCProperty` folder into
  `BepInEx/plugins/`. Alternatively, place the standalone `NamedNPCProperty.dll`
  and this README in `BepInEx/plugins/NamedNPCProperty/`.
- Start or restart Silverpine. Install only one copy of the plugin DLL.

## Automatic ownership

Set **MapZone > zoneName** on each property tile, including tiles underneath
doors, walls, beds, and furniture. Examples:

| Tile zone name | Owner |
| --- | --- |
| `Hayden - Garage` | Hayden |
| `Mara Vell - House` | Mara Vell |
| `Mara Vell - Garden` | Mara Vell |
| `Mara Vell - House - Bedroom` | Mara Vell |
| `Hayden's shop - Front` | Hayden |
| `Mara Vell's tavern - Comon` | Mara Vell |
| `James' Forge - Yard` | James |
| `Hayden's Odd Little Place - Back Corner` | Hayden |
| `Fish's Abode` | Fish |
| `Fish's Abode - House` | Fish |

Any nonempty property label after `NPC Name - `, `NPC Name's `, or `NPC Name' `
works, including shops, taverns, garages, and any other wording. The player's
character name also works, such as `Rowan - Workshop`. Room labels
after a dash are unrestricted: `Comon` works exactly as written; there is no
room-name dictionary or spelling requirement. NPC names must match a
loaded NPC's complete display name. Matching ignores capitalization, repeated
whitespace, curly apostrophes, and en/em dashes. Partial or duplicate NPC names
are not guessed. Bare `Hayden's` without any following text does not match.

Custom NPCs use their full in-game display name, just like base NPCs. They must
be loaded and initialized in the current world to resolve automatic ownership.
The **Enter Area Name** dialog shown when constructing a floor accepts dashes
and curly apostrophes. The submitted name is preserved as typed; other native
character restrictions still apply.

Ownership applies to the explicitly labeled tiles. Labeling one tile does not
claim nearby unlabeled land. Irregular shapes and disconnected rooms are
supported. Existing NPC plots remain in place when you add property.

### Compact property boxes

Owned tiles generate larger rectangular plot boxes, reducing repeated owner
labels in the property overlay. A filled rectangular building needs one box;
a stepped building can use a few large boxes instead of one strip per floor row.

Each connected group of tiles with the same owners and player access is packed
independently. The plugin compares horizontal and vertical layouts, keeps the
one with fewer boxes, and favors larger boxes when the counts match. Every box
covers only actual owned tiles: courtyards, gaps, and neighboring owners stay
outside it. Complex outlines still require multiple rectangles.

Room labels can share a compact plot box when their owners match. Door knocking
uses the connected property, even when a room has different owners. Transfers
and permissions still use individual tiles. Vanilla plots keep their original bounds.
Existing saves rebuild these boxes automatically after restarting with the update.

## Preserving vanilla properties

Automatic ownership skips Silverpine 1.7.3's existing property names and their
` - Subarea` labels. For example, `Gareth's Tavern - Common Room` retains its
native public-door, furniture, bed, and building permissions. Gareth's private
doors keep their original ownership and locking behavior. The plugin does not
change native NPC functions or their routines.

Protected names are `Abandoned Shed`, `Acacia's Den`, `Aldric's Store`,
`Bathhouse`, `Celandine's and Oriana's Home`, `Dungeon`, `Gareth's Tavern`,
`Guild Hall`, `Hayden's Bakery`, `Hayden's House`, `Jail`, `Orson's Hunting Cabin`,
`Redmere House`, `Rosalyn's Shop`, and `Watchtower`. Matching normalizes case,
whitespace, apostrophes, and dashes. Protection follows these names, including
when another mod relocates a building.

New names such as `Gareth - Garage`, `Gareth's Tavern Annex`, `Hayden - House`,
and `Fish's abode` still assign ownership automatically. A new building using
an existing protected name also keeps native behavior until explicitly mapped.
Use a distinct name for a new building you want to manage independently.

Preserved locations remain in **Detected properties**. Selecting one explains
that its ownership is controlled by the game; an empty mod owner selection
does not mean the underlying vanilla property is unowned. **Apply property settings** or
**Transfer + rename tiles** deliberately overrides preservation for matching
tiles. These actions affect all tiles with that property name, including its
subareas. Removing the explicit mapping restores native handling if the tiles
still have their original protected names.

### Repairing public doors affected by older versions

Versions through 1.1.3 could assign public vanilla doors to the NPC named in the
room label, allowing native routines to lock them. Their original owner lists
were preserved during saving, but a resulting locked state could be saved.

After updating and restarting, open **Inventory > Mods > Named NPC Property >
Overview** and select **Unlock unowned vanilla doors**, then save. The button
shows the current number of eligible doors. It unlocks active, locked doors
with no owners and no item-key requirement in protected vanilla zones, excluding
explicitly mapped properties. It leaves private, keyed, and managed custom
doors alone. Lock states are not reset automatically: use the repair when you
want those eligible doors unlocked, including any you intentionally left locked.

## Custom property names and multiple owners

1. Load your world and open **Inventory > Mods > Named NPC Property**.
2. Select **Property names and owners > This save**, then **New mapping**.
3. Enter a tile name such as `Redmere Family House`. **Use current property**
   selects the property underneath the player, or copies an unmanaged tile's name.
4. Check every NPC who should own the property, optionally including **Player**.
   The text field above the
   checkboxes filters the NPC list.
5. Select **Apply property settings**, then save your game.

Give the property's tiles that zone name using your tile editor. **Apply property settings**
sets the matching rule while keeping existing tile names. Subareas such as
`Redmere Family House - Kitchen` inherit the mapping. A more specific mapping
such as `Redmere Family House - Guest Wing` can have different owners.

Explicit mappings take priority over automatic name matching. Select an existing
mapping to edit its name or owners. **Remove save mapping** restores matching
global defaults, or automatic matching if no global rule applies. Changing a mapping's name releases its old name;
rename the tiles as well if you want them to keep matching. If the destination
already has a mapping in that scope, the editor keeps both mappings unchanged.
Select the destination directly to edit it.

The **Search** field under **Detected properties** filters the property list as
you type. It matches partial property names without regard to capitalization;
**Clear** restores the complete list. This filter is separate from NPC search
and the editable property tile name. **This save** shows the effective settings
for this world. **Global** shows the global defaults even when this save overrides
them. A save-only mapping has no owners selected in the global view.

The menu occupies almost the entire scaled screen. Separate columns hold the
property list, property settings, and owners, each with its own scrolling area.
Both lists remain searchable; selected properties are highlighted, and **Close**
stays at the top. Modding Tools scales the interface to the game's resolution.

**This save** mappings are stored **inside the current world's save**, using an invisible
data prefab registered through Modding Tools. They do not apply to unrelated
saves. NPC tags are saved by full display name; if an NPC is renamed, update
their tag. Missing or ambiguous NPC names do not acquire ownership. Save the
game after editing mappings. Automatic `NPC Name - Property` rules need no
additional mapping data.

### Public properties and private rooms

Select a property, keep or choose its owners, and enable **Public property: keep
doors unlocked**. Click **Apply property settings** for this save or **Save global
settings** for all saves.

- Doors on matching tiles unlock immediately and stay unlocked. Native
  `LockOwnedDoors` and `LockAllDoors` attempts leave those doors unlocked.
- Owners remain assigned. Public entry does not grant building/deconstruction,
  bed, furniture, or permanent key access. Those permissions keep their existing rules.
- Entering a public door does not trigger the native private-space accusation.
- Doors still open and close normally; public access does not hold them open.
- All matching door tiles are public, including an explicitly mapped door with a
  special item-key requirement. The key field itself is not changed.
- Turning public access off permits normal locking again. It does not immediately
  lock the doors; the owner can lock them through their usual routine.

Public status follows the same scope and subarea precedence as ownership. For
example, map `Eveline - Shop` to Eveline with public access on, then create
`Eveline - Shop - Bedroom` with Eveline as owner and public access off. Label
the bedroom door's tile with that bedroom zone. In the same scope, the bedroom
rule overrides the public parent. A save-specific parent still overrides global
subareas; create private exceptions in that save's scope when using a local parent.

Existing saves and global files default to private access. Vanilla buildings
retain their original handling unless deliberately mapped. Public settings
apply only to the property names you configure, without changing NPC routines.

### Global family ownership across saves

Use **Property names and owners > Global: all saves** for recurring households
such as the Redmeres:

1. Select an existing property or **New mapping**.
2. Enter the shared zone name, for example `Redmere Family House`.
3. Select each family member by their full NPC display name.
4. Select **Save global settings**. The mapping is saved immediately and applies
   to matching tiles in every save using this game installation.

Subareas such as `Redmere Family House - Kitchen` inherit the family owners.
Each loaded family member gets the same shared ownership, keys, door access,
and invitation handling as a save-specific co-owner. No family members are
guessed or assigned automatically. Global rules store full names, so they resolve
the correct NPC IDs in each world; absent members remain in the mapping for when
they load. Ambiguous names do not resolve. **Player (each save's character)**
optionally grants the current player ownership in every matching world.

The order of precedence is **This save > Global > automatic name matching**.
Within each scope, the most specific matching room wins. A save-specific parent
also overrides a more specific global room, so a local transfer or reassignment
can replace the whole family's ownership in just that world. Global mode shows
the saved global owners even when this world overrides them. Remove a local
mapping to restore its matching global default. **Remove global mapping** only
removes the global rule; local mappings remain intact.

Global mappings are explicit assignments. Mapping the protected vanilla name
`Redmere House` deliberately replaces native ownership on its matching tiles,
including subareas. Use `Redmere Family House` for a separate custom building
if the original house should keep its native owners and private/public layout.
Simply installing this update adds no mappings and preserves vanilla behavior.

The plugin creates this file on first startup:

`BepInEx/config/NamedNPCProperty/global-properties.json`

It is shared by saves in this installation, separate from world save data. Copy
it separately when moving your global setup to another installation. Release
archives do not contain or replace this file. It can also be edited by hand:

```json
{
  "version": 1,
  "properties": [
    {
      "name": "Example Family House",
      "owners": ["First NPC Full Name", "Second NPC Full Name"],
      "playerOwned": false,
      "publicAccess": false
    }
  ]
}
```

Replace the example names with actual NPC display names. Set `publicAccess` to
`true` to keep the property's doors unlocked; omitting it defaults to `false`.
After manual edits,
choose **Overview > Reload global mappings from JSON**, reload a world, or
restart the game. Invalid JSON retains the previously loaded mappings and shows
an error; editor actions will not overwrite an invalid file. Global writes use
a temporary file and replace the previous file only after writing succeeds.

## Transfer property by renaming its tiles

1. Open **Inventory > Mods > Named NPC Property > Property names and owners > This save**.
2. Select the property in **Detected properties**, or stand on it and choose
   **Use current property**.
3. Uncheck the old owners and select exactly one NPC or **Player**.
4. Select **Transfer + rename tiles**, then save your game.

The transfer replaces the owner portion of every matching tile name, including
its named subareas, and updates door, bed, furniture, and building permissions:

| Before | Recipient | After |
| --- | --- | --- |
| `Hayden - Garage` | Mara Vell | `Mara Vell - Garage` |
| `Hayden's tavern - Front` | Mara Vell | `Mara Vell's tavern - Front` |
| `Hayden's tavern - Comon` | Player named Rowan | `Rowan's tavern - Comon` |
| `Family House - Kitchen` | Hayden | `Hayden - Family House - Kitchen` |

Property and room wording is preserved; typographic apostrophes, dashes, and
whitespace are normalized. A property without an owner prefix gains one.
`Hayden - House` and `Hayden - Garage` are separate properties. Transferring a
parent property includes its ` - Subarea` tiles and replaces their old owner
overrides. All loaded tiles matching that property name are included; use
distinct property names for buildings you want to transfer independently.

The destination cannot already belong to another named property. A failed
rename restores the original tile names and owner mappings. Player ownership
grants building, sleep, and door access immediately without needing a key.
After an NPC transfer, only the current owners' keys or access grants apply.
Native door-specific item keys and the bed's ordinary invitation/relationship
rules still work. Doors keep their current open/locked state during transfer;
an authorized owner can unlock them when opening them.

Transfers save an authoritative owner mapping along with the renamed tiles.
They affect only the loaded world, including when the previous owners came
from a global family mapping. The global JSON remains unchanged.
Transfers preserve public/private settings on the transferred tiles, including
room exceptions, while assigning every transferred room to the recipient.
A private wing keeps its policy even if only its subrooms have tiles. New rooms
built under that wing after the transfer inherit the same policy.
Apply changes to the public checkbox separately before transferring; the transfer
button uses the property's saved access settings.
You can also transfer automatically named tiles manually by replacing their
owner prefix in your tile editor. **Apply property settings** remains available for shared
ownership. Version 1 and 2 world mapping data load in version 3 without acquiring
public access; earlier NPC-only data also retains its original player permissions.

## Keys, doors, beds, and building

- Doors on managed named property receive all its NPC owners. The game's existing
  lock routines use that owner list. Managed door unlocking checks the current
  owners, including after a transfer; authorized players can open locked doors.
  The plugin does not impose a new lock schedule. Use the NPC's normal
  lock/unlock routine arguments to control when private doors are locked.
  Explicit public properties keep their doors unlocked regardless of those routines.
- Custom NPCs with any named property become eligible for the **existing
  key-giving event at relationship 80**, checked at the beginning of each
  in-game day. The NPC must subsequently reach the player and start the event.
  Another pending event is not overwritten, and an active key offer is not
  duplicated. Each custom co-owner can give their own key.
- A key belongs to its NPC and opens their property's doors. A previously
  gifted key also covers property assigned to that NPC later.
- Keys retain the native name **`House Key (NPC full display name)`**, such as
  `House Key (Mara Vell)`. One NPC's key covers all property currently assigned
  to that NPC, regardless of whether its label says House, Shop, or Garage.
- A gift/unlock flag grants lasting property access, matching the game's
  saved unlock behavior. Holding a matching key also grants access while held.
- **Any co-owner's key** grants access to shared property. It does not grant
  access to another co-owner's separate properties.
- Property access enables the native building/deconstruction checks, furniture
  pickup, and bed use. Ordinary requirements such as roof coverage, tools,
  materials, temperature, and tiredness still apply. Mods that independently
  bypass building restrictions retain their own behavior.
- The native `Bed` component has one owner field. A current owner in the group
  is retained, otherwise one group member fills that field. The plugin checks
  **all** tile owners for key-based sleep permission. Overnight invitations also
  recognize every co-owner, as described below. Native relationship-based bed
  permission continues to use the bed's internal owner field.
- Existing NPC functions, routines, and the key-giving implementation are not
  patched or replaced. The plugin adds ownership data and hooks property/object
  permission checks. The original game DLL is not edited.

## Overnight invitations on shared property

When an NPC grants the native **sleepover invitation**, every existing active bed
on tiles owned or co-owned by that NPC receives **24 in-game hours** of sleep
permission. The bed's single internal owner field does not restrict which
co-owner can invite you. This covers all their named properties and rooms;
it does not use the door-knocking connectivity or hearing-distance restrictions.

An invitation excludes tiles assigned solely to another NPC, including a more
specific room override or property transferred away before the invitation.
It grants temporary sleep permission; keys, door locks, building permissions,
and property ownership stay as they were. Roof coverage and the game's other
ordinary sleep requirements still apply.

The plugin observes the exact confirmation emitted by Silverpine 1.7.3's native
`offer_sleepover` action through `UpperNotificationUI.OneOff`. It then sets the
eligible beds' existing `remainingFreeForUseHours` timer. The native NPC function
is neither patched nor replaced. Ordinary conversation wording does not create
permission, and ambiguous NPC confirmation names are not guessed.

The native bed timer handles hourly expiry and save/load. Rescanning ownership
does not renew it. The extension preserves any longer existing allowance on a
shared bed; the original function retains its own behavior for beds assigned
directly to the inviting NPC. Beds added after an invitation need a later
invitation or the usual ownership/key access.

## Local door knocking

Any active NPC inside the same connected property can answer a locked door,
including a visitor. The game picks one eligible NPC at random. Owners and
visitors have the same chance. NPCs need an initialized routine and a usable
path to reach the player.

A knock at `Eveline's House - Front` can reach someone in
`Eveline's House - Bedroom` through `Eveline's House - Hall`. Label the floor
under the doors and the connecting tiles. Tiles must share a side. A missing
tile, a different property, or diagonal contact alone cannot connect rooms.

| Door tile | NPC tile | Can hear across connected tiles |
| --- | --- | --- |
| `Eveline's House - Front` | `Eveline's House - Bedroom` | Yes |
| `Eveline - House - Front` | `Eveline - House - Upstairs` | Yes |
| `Eveline - House - Front` | `Eveline - Garage` | No |
| `River Inn - Front` | `River Inn - Upstairs - Bedroom` | Yes, with a shared `River Inn` mapping |

For a custom building, create a mapping for the common property name, such as
`River Inn`. More specific mappings can give rooms their own owners and door
policies. Without a common parent, separately mapped custom properties stay
separate. Detached buildings remain separate even if their names and owners match.

- **Knock on the Door** reaches awake NPCs up to **12 tiles** away.
- **Bang on the Door** reaches up to **24 tiles** and can wake a sleeping NPC.
- Distance is horizontal plus vertical tile distance. The player must stay
  beside the door when selecting a dialog action. Old prompts stop working
  if the door opens, unlocks, or becomes inactive.

The selected NPC uses the game's `RoutineArgument_AnswerDoor` and normal
dialogue. Another local knock cannot restart an active response. A visitor can
open the knocked door and pass ordinary locked doors on the route through that
building. Each lock returns to its previous state as the door opens. Interior
doors requiring a specific item key keep that requirement. Answering gives
the visitor no title, keys, or lasting permission. Owner access, private-room
rules, and vanilla doors outside managed property keep their usual behavior.

## Refresh, configuration, and persistence

The overview shows detected owners, tile/door/bed counts, and individual key
access. **Rescan named tiles** refreshes ownership and finds active named
`MapZone` components missing from the game's zone registry. This can happen
when a tile inspector changes an initially unnamed zone's field directly.
Rescanning registers these through the native `SetZoneName` method without
replacing a different active zone already registered at the same position.

The rescan report lists scanned tiles, recovered zones, unassigned names, and
vanilla zone names whose original behavior is preserved.
**Detected properties** includes unmatched zone names so you can search for
them, select one to see the matching problem, and assign an explicit owner.
For example, `Fish's Abode` remains visible if Fish is missing or the name
does not match a loaded NPC. No ownership is guessed for unmatched names.
Every two seconds the plugin checks registered zone labels, active tiles and
character names. It reuses the current indexes when those inputs are unchanged.
Edits and loading trigger a fresh scan. Doors and beds synchronize before use.
Only an explicit rescan searches the whole active scene.

Main-menu settings are also available at **Modding Tools > Named NPC Property**.
The configuration file is generated at:

`BepInEx/config/Saelac.Silverpine.NamedNPCProperty.cfg`

- `General.Enabled`: defaults to `true`.
- `General.CustomNPCKeyOffers`: defaults to `true`; changes only the plugin's
  extra eligibility checks for custom NPCs.

Derived door, bed, and furniture ownership is temporarily restored to its
original value during serialization, then reapplied. It is reconstructed from
zone labels/mappings on load, so renaming a property or removing a mapping does
not leave stale ownership baked into the affected objects. Saved native key
gifts and plot unlocks keep their normal persistence.

Keep this plugin installed when using saves containing custom owner mappings.
If it is absent, the game's normal missing-prefab handling skips the metadata;
Modding Tools provides its documented missing-prefab recovery behavior.

## Modding Tools lifecycle

This plugin follows the [Modding Tools lifecycle documentation](https://github.com/Silverpine-Modding/Silverpine-Saelac-Modding-Tools/blob/main/SILVERPINE_PLUGIN_LIFETIME.md):

- Harmony patches, static load hooks, menu registrations, and the serialized
  prefab registration are installed in `Awake` and remain for the process.
- The BepInEx plugin's bootstrap `OnDestroy` only logs. It does not unpatch,
  unregister, remove callbacks, or discard runtime property state.
- Temporary UI windows derive from `ModToolBehaviour`, attach their supplied
  `ModToolSession`, and release it when closed. Framework close/disable/destroy
  handling is inherited.
- Only the current world's generated plot objects and ownership snapshots are
  reset for save changes. The data component clears only its own instance
  reference when destroyed; its registered template stays registered.
- Persistence uses `SerializablePrefabs.Register` with template save exclusion,
  restored-instance activation, and an owner-specific restore callback.

## Build and checks

Clone this repository into `Plugin Development/NamedNPCProperty` beneath your
Silverpine installation. The plugin references the installed game, BepInEx,
and Modding Tools assemblies. Use a .NET 9 SDK for the checks.

The test project also compiles the unmodified native `NPCFunction_OfferBed.cs`
as well as `RoutineArgument_LockAllDoors.cs` and `RoutineArgument_AnswerDoor.cs`
from your local AssetRipper script export at
`export/AssetRipper_export_20260722_191903/Scripts/Assembly-CSharp/` beneath the
game root. Adjust that reference in `Tests/NamedNPCProperty.Tests.csproj` if
your own export uses a different directory. Game assemblies and exported game
source are not distributed in this repository or release.

From the game installation directory:

```powershell
dotnet build 'Plugin Development/NamedNPCProperty/NamedNPCProperty.csproj' -c Release
dotnet build 'Plugin Development/NamedNPCProperty/Tests/NamedNPCProperty.Tests.csproj' -c Release
dotnet 'Plugin Development/NamedNPCProperty/Tests/bin/Release/net9.0/NamedNPCProperty.Tests.dll'
```

The **429 automated checks** execute the actual ownership controller, name
matcher, transfer, door and sleepover handlers, mapping codec, and metadata store against
a small simulated world. They cover owner/key changes, rollback, player rights,
shared owners, version 1 save migration, and local knock boundaries. Sleepover
tests run the unmodified exported native `NPCFunction_OfferBed` action with the
notification hook connected, including secondary co-owners and permission
boundaries. They inspect the
installed game and compiled plugin with Mono.Cecil to check patch targets,
native invitation/key hooks, Modding Tools integration, and bootstrap lifecycle.
They also cover floor-name validation, both Fish labels, recovery of missing
zone registrations, unmatched-name diagnostics, and inactive/overlapping zones.
Vanilla preservation checks cover public/private/rented doors, beds and furniture,
new property additions, explicit transfers, mapping removal, and the scoped
manual public-door repair. Native asset inspection confirms every distinct
nonempty zone label in the installed game is covered by the protected names.
Rectangle checks include all 512 three-by-three tile arrangements, 150 irregular
properties, courtyards, disconnected buildings, a 10,000-tile rectangle, stable
layouts across registration orders, and owner/player-access boundaries.
Global mapping checks cover JSON roundtrips, family/subarea ownership, scope
precedence, world changes, local transfers, missing/duplicate names, native
protection, invalid files, failed writes, and manual JSON edits.
Public-access tests run the unmodified exported native `RoutineArgument_LockAllDoors`
against shared public/private rooms, check entry versus ownership permissions,
preserve access settings through transfers and rollback, and verify legacy save
and JSON migration, disabled/loading behavior, and compiled door-patch connections.
Additional checks cover cache invalidation, item discovery, duplicate mapping
names, nested room transfers, save boundaries and registration cleanup.
Door tests exercise cross-room responses, visitor access, disconnected buildings,
lock restoration, and the exported native answer routine through dialogue cleanup.
Unity rendering and live gameplay require a separate in-game check.

### Repeating the performance measurements

Run the test executable with the optional benchmark flag after building.

```powershell
$env:DOTNET_TieredCompilation = '0'
dotnet 'Plugin Development/NamedNPCProperty/Tests/bin/Release/net9.0/NamedNPCProperty.Tests.dll' --benchmark
```

The benchmark runs the controller with 48 NPCs, 4,800 named tiles, 96 room
labels, 24 explicit mappings, 384 objects and 40 inventory items. It reports
median time and managed allocations per call across five warmed batches.
The test doubles do not simulate Unity rendering, native engine calls or frame rate.

Recommended in-game check: label a small property with a bed and door, assign two
owners, confirm protection before receiving either key, receive a key at the
next eligible day, then test door unlocking, building, sleep, save/load, and
transferring it to another NPC and the player. Knock while a visitor is in a
connected bedroom and the owner is in another building. Verify that the visitor
responds and that the lock remains in place afterward. Have a co-owner
offer a sleepover before receiving a key; verify every shared bed works, the
allowance survives save/load, and it expires without granting building or door access.

## Credits

Created by **Saelac and ChatGPT**.
