# Named NPC Property 1.3.1

This update reduces background work in large settlements and fixes ownership
and door-access issues when editing, transferring, or loading properties.

## Changes

- Reuse the detected property list, search results, and NPC roster between
  edits. The global view now shows the correct owners and public status even
  when this save overrides them.
- Reuse unchanged plot objects and compact rectangular buildings in one pass.
  Adding a floor tile only searches newly managed land for existing items.
- Check the player's inventory once per batch of furniture and items. Door
  and building interactions still see newly gained or removed keys immediately.
- Preserve private wings and nested public rooms during transfers, including
  rooms without their own loaded floor tiles. A failed rename rolls back tiles
  that already changed.
- Prevent an edited mapping from overwriting a different mapping during a rename.
  Reject oversized owner lists and concatenated global JSON documents before
  writing. Previously loaded global settings remain active if a reload fails.
- Keep per-save mappings within their world, restore original ownership on
  inactive objects, and ignore old knock prompts once a door opens or unlocks.
- Keep existing save formats, vanilla property handling, and the Modding Tools
  bootstrap lifecycle. The plugin leaves native NPC functions and routines intact.

## Performance and validation

In a simulated world with 48 NPCs, 4,800 tiles, 384 objects, and 40 inventory
items, a periodic refresh allocated **4,224 bytes**, down from **2,056,737 bytes**
in 1.3.0. Repeated requests for the unchanged property list allocated **zero bytes**
in the test harness. The README includes the benchmark command.

Both Release builds completed with zero warnings and errors. All **395 automated
checks** passed, including the game's exported sleepover and lock-all-doors
actions, save compatibility, and installed assembly checks. These measurements
cover the .NET test harness. Live Unity gameplay, rendering, and frame rate
were not tested.

## Installation

Requires Silverpine 1.7.3, BepInEx 5, and
[Modding Tools 1.10.0 or newer](https://github.com/Silverpine-Modding/Silverpine-Saelac-Modding-Tools/releases).
Built against Modding Tools 1.15.0.

Close Silverpine and extract `NamedNPCProperty-1.3.1.zip` into `BepInEx/plugins/`.
The archive contains the `NamedNPCProperty` folder with the DLL and README.
Alternatively, replace `BepInEx/plugins/NamedNPCProperty/NamedNPCProperty.dll`
with the standalone DLL. Keep one installed copy and restart the game.
Your existing saves and global mapping file can stay in place.

Created by **Saelac and ChatGPT**.
