# Named NPC Property 1.4.0

Any eligible NPC in a connected property can now answer the door. Eveline can
answer the front door from her bedroom, and a visitor can answer while she's
away at her shop.

## Connecting rooms

- Use room labels such as `Eveline's House - Front`, `Eveline's House - Hall`
  and `Eveline's House - Bedroom`. Label each connecting floor tile, including
  those under doors. Tiles connect along shared edges.
- For a custom property, map the common name, such as `River Inn`. Rooms can
  have different owners or public access settings.
- Detached buildings stay separate even when they have identical labels.
  `Eveline - House` and `Eveline - Garage` also stay separate when they touch.

## Answering the door

One eligible NPC is chosen at random. Normal knocks reach awake NPCs within
12 tiles. Banging reaches 24 tiles and includes sleepers. The game handles
pathfinding and dialogue through its existing answer-door routine.

Visitors can open the entrance and pass ordinary locked doors on their route
while answering. The locks are restored immediately as the doors open.
Special interior item keys remain required. Answering grants no ownership,
permanent access or keys. Vanilla NPC functions and routines remain unpatched.

## Installation and checks

Requires Silverpine 1.7.3, BepInEx 5, and
[Modding Tools 1.10.0 or newer](https://github.com/Silverpine-Modding/Silverpine-Saelac-Modding-Tools/releases).
Built against Modding Tools 1.15.1.

Close Silverpine and extract `NamedNPCProperty-1.4.0.zip` into `BepInEx/plugins/`.
Alternatively, replace `BepInEx/plugins/NamedNPCProperty/NamedNPCProperty.dll`
with the standalone DLL. Keep one installed copy. Existing saves and global
mappings need no conversion.

Both Release builds completed with zero warnings and errors. All 429 automated
checks passed, including simulated visitor passage, cross-room and detached
property cases, the exported native answer-door action, and installed game
assembly checks. Live Unity gameplay was not tested.

Created by **Saelac and ChatGPT**.
