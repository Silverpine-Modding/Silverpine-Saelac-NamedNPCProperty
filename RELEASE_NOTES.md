# Named NPC Property 1.1.5

Assign custom buildings to NPCs through tile names, share property between
co-owners, and transfer buildings to another NPC or the player.

## Changes in 1.1.5

- Compact owned tiles into larger rectangular plot boxes, reducing repeated
  owner labels and horizontal lines in the property overlay.
- Choose a compact layout independently for each connected ownership area by
  comparing horizontal and vertical packing. Prefer fewer boxes and larger
  rectangles when counts match. A filled building uses one box; a stepped test
  building matching the reported shape uses two boxes instead of eight strips.
- Preserve exact tile coverage, including courtyards, gaps, disconnected buildings,
  co-owner boundaries, and player-access boundaries. No bounding box claims extra land.
- Keep room-based knocking, transfers, native property protection, and NPC functions
  unchanged. Existing saves regenerate compact boxes after a game restart.

## Vanilla protection retained from 1.1.4

- Automatic ownership preserves Silverpine's existing property names and their
  subareas. Public doors in places such as Gareth's tavern retain their original
  owner lists, so naming detection no longer makes them eligible for NPC locking.
- Vanilla beds, furniture, plot permissions, door keys, and interactions keep
  native handling. Native NPC functions and routines remain unpatched.
- New names such as `Gareth - Garage`, `Gareth's Tavern Annex`, and `Fish's abode`
  still work automatically. Explicit owner mappings and transfers can deliberately
  override a protected property. Removing the mapping restores native handling
  when the tiles still have their protected names.
- Preserved vanilla names remain selectable with a clear status message.
  Rescan reports how many vanilla zone names it preserved.
- Added **Unlock unowned vanilla doors** to the Overview. Earlier versions could
  leave a saved public door locked. This manual action unlocks only active,
  ownerless, keyless doors in preserved vanilla zones, excluding explicitly mapped
  properties. Private, keyed, and managed custom doors retain their lock states.

Protection follows vanilla names, including relocated buildings. A newly built
property using exactly the same protected name also needs an explicit assignment;
use a distinct name when it should be managed separately from the vanilla building.

## Features

- Automatic ownership from full-name labels such as `Hayden - Garage`,
  `Hayden's shop - Front`, and `Mara Vell's tavern - Comon`.
- Custom property names with multiple NPC owners and optional player ownership.
- Searchable property and NPC lists in the resolution-scaled Modding Tools window.
- Transfers rename the owner portion of matching tiles while preserving property
  and room labels, and update beds, doors, furniture, and building permissions.
- Custom NPCs with property can offer the native house key at relationship 80,
  checked at the beginning of each in-game day. Any co-owner's key grants shared access.
- An overnight invitation from any co-owner permits all existing beds on their
  owned or co-owned tiles for 24 in-game hours, with native timer saving and expiry.
- Knocking calls only nearby owners in the door's exact connected zone;
  distant buildings and different zones cannot answer each other's doors.
- Ownership mappings are stored in the current world's save through Modding Tools.
  Base NPC functions, routines, and the native key-giving implementation remain unpatched.

## Requirements and installation

Requires Silverpine 1.7.3, BepInEx 5, and
[Modding Tools 1.10.0 or newer](https://github.com/Silverpine-Modding/Silverpine-Saelac-Modding-Tools/releases).

Close the game and extract `NamedNPCProperty-1.1.5.zip` into `BepInEx/plugins/`.
The archive contains the `NamedNPCProperty` folder with the DLL and README.
Alternatively, put the standalone `NamedNPCProperty.dll` into
`BepInEx/plugins/NamedNPCProperty/`. Keep one installed copy and restart the game.

Open **Inventory > Mods > Named NPC Property** to manage owners and transfers.
Save the game after changing property mappings or transferring a building.
Modding Tools is a separate dependency; game assemblies and player data are not included.

If public doors were affected by an earlier version, restart with this update, select
**Overview > Unlock unowned vanilla doors**, and save. The button shows the number
of eligible doors. It also unlocks any intentionally locked doors meeting those
criteria; it never runs automatically.

## Validation

- Release build completed with zero warnings and errors.
- All 287 automated controller, native-action, and installed-assembly checks passed.
- Rectangle coverage verified across all 512 three-by-three tile arrangements,
  150 irregular properties, disconnected buildings, and a 10,000-tile rectangle.
- Inspected 6,729 native zone components; all 28 distinct nonempty vanilla zone
  names are covered by the protection rules, including the tavern's 148 zone tiles.
- Live Unity gameplay and rendering still need in-game testing.

## SHA-256

`NamedNPCProperty.dll`: `A7B162DA6B53F42AB2C582593682BD895518A6D592CB9EC050EE710E938BB3E0`

Created by **Saelac and ChatGPT**.
