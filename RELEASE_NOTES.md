# Named NPC Property 1.1.3

Assign custom buildings to NPCs through tile names, share property between
co-owners, and transfer buildings to another NPC or the player.

## Changes in 1.1.3

- The floor-construction **Enter Area Name** dialog accepts dashes and curly
  apostrophes while preserving the submitted text and other native restrictions.
- **Rescan named tiles** recovers active named `MapZone` components missing from
  the native registry, including direct inspector edits to initially unnamed zones.
- Unmatched zone names remain searchable in **Detected properties**. Select one
  to see why it has no matching owner, or assign owners explicitly.
- Rescan reports scanned tiles, recovered zones, and unassigned names in the UI
  and log. Existing active zones at the same position are preserved.
- Confirmed `Fish's Abode` and `Fish's Abode - House` resolve to a loaded custom
  NPC whose full display name is `Fish`. Base NPC functions remain unpatched,
  and bootstrap `OnDestroy` continues to retain all persistent hooks.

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

Close the game and extract `NamedNPCProperty-1.1.3.zip` into `BepInEx/plugins/`.
The archive contains the `NamedNPCProperty` folder with the DLL and README.
Alternatively, put the standalone `NamedNPCProperty.dll` into
`BepInEx/plugins/NamedNPCProperty/`. Keep one installed copy and restart the game.

Open **Inventory > Mods > Named NPC Property** to manage owners and transfers.
Save the game after changing property mappings or transferring a building.
Modding Tools is a separate dependency; game assemblies and player data are not included.

## Validation

- Release build completed with zero warnings and errors.
- All 228 automated controller, native-action, and installed-assembly checks passed.
- Live Unity gameplay and rendering still need in-game testing.

## SHA-256

`NamedNPCProperty.dll`: `89BF113ED95417F39EB2B404267E242F7D1E00443737574A80210AA36D7B2266`

Created by **Saelac and ChatGPT**.
