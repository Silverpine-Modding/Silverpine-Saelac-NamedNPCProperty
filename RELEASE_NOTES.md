# Named NPC Property 1.1.2

Assign custom buildings to NPCs through tile names, share property between
co-owners, and transfer buildings to another NPC or the player.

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

Close the game and extract `NamedNPCProperty-1.1.2.zip` into `BepInEx/plugins/`.
The archive contains the `NamedNPCProperty` folder with the DLL and README.
Alternatively, put the standalone `NamedNPCProperty.dll` into
`BepInEx/plugins/NamedNPCProperty/`. Keep one installed copy and restart the game.

Open **Inventory > Mods > Named NPC Property** to manage owners and transfers.
Save the game after changing property mappings or transferring a building.
Modding Tools is a separate dependency; game assemblies and player data are not included.

## Validation

- Release build completed with zero warnings and errors.
- All 199 automated controller, native-action, and installed-assembly checks passed.
- Live Unity gameplay and rendering still need in-game testing.

## SHA-256

`NamedNPCProperty.dll`: `61609B197A2D1E5D2E9481C0371DB0521A96B73A647DE0B466423C8C4D418B5A`

Created by **Saelac and ChatGPT**.
