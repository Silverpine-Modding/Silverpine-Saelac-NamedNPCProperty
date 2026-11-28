# Named NPC Property 1.3.0

A larger property editor and public spaces that keep their NPC owners while
leaving doors unlocked.

## Changes

- Expand the menu from 1160 x 900 to 1840 x 1016 design units, within the
  resolution-scaled 1920 x 1080 canvas. Separate scrolling columns hold the
  searchable property list, settings, and searchable owner list.
- Add **Public property: keep doors unlocked** to save-specific and global
  mappings. Applying it unlocks matching doors and blocks subsequent native
  `LockOwnedDoors` and `LockAllDoors` locking attempts.
- Keep NPC ownership and normal building, bed, furniture, and key permissions.
  Public entry does not grant ownership privileges or trigger a private-space
  accusation. Doors can still close normally.
- Allow private rooms inside public properties through more specific mappings.
  Existing save/global precedence also applies to public/private status.
- Preserve public/private room policies when transferring a building to another
  NPC or the player. Turning public access off restores normal lock behavior;
  it does not immediately lock the door.
- Store public settings in version 3 world metadata and optional `publicAccess`
  fields in global JSON. Existing version 1/2 saves and JSON without the new
  field load with private access.
- Preserve vanilla handling for unmapped buildings, compact property boxes,
  shared keys and invitations, local knocking, and the Modding Tools lifecycle.
  Native NPC functions and routines remain unpatched.

## Using public properties

Open **Inventory > Mods > Named NPC Property > Property names and owners**.
Select **This save** or **Global: all saves**, select a property and its owners,
then check **Public property: keep doors unlocked** and apply/save the settings.
For a private bedroom, create a more specific room mapping in the same scope
and leave public access off. Make sure the bedroom door's tile uses that zone.

Public status affects every matching door, including an explicitly mapped
special-key door. No properties become public merely by installing the update.
Transfers use saved public/private settings; apply access changes separately.

## Installation

Requires Silverpine 1.7.3, BepInEx 5, and
[Modding Tools 1.10.0 or newer](https://github.com/Silverpine-Modding/Silverpine-Saelac-Modding-Tools/releases).
Built against Modding Tools 1.13.1.

Close the game and extract `NamedNPCProperty-1.3.0.zip` into `BepInEx/plugins/`.
The archive contains the `NamedNPCProperty` folder with the DLL and README.
Alternatively, replace `BepInEx/plugins/NamedNPCProperty/NamedNPCProperty.dll`
with the standalone DLL. Keep one installed copy and restart the game.

Save your game after editing save-specific settings or transferring property.
Global changes are written immediately to
`BepInEx/config/NamedNPCProperty/global-properties.json`; releases do not replace
that file. Game assemblies, exported game source, and player data are not included.

## Validation

- Release build completed with zero warnings and errors.
- All 361 automated ownership, public-access, global JSON, native-action,
  rectangle, and installed-assembly checks passed.
- Public/private room tests execute the game's unmodified LockAllDoors action.
- Compatibility checks verify the door patch targets and persistent Modding
  Tools lifecycle. Existing permissions, vanilla preservation, and save migration
  regression checks pass.
- Live Unity gameplay and rendering still need in-game testing.

## SHA-256

`NamedNPCProperty.dll`: `197BE6D5B67490C4CEB04937521BCA5F8A3560FD10760466537814A86E29E95E`

Created by **Saelac and ChatGPT**.
