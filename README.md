# CampTools

A SharpPluginLoader 2.0.0 plugin for Monster Hunter: World for everything
between missions: the game's own menus and NPC talks run faster, Poogie stands
still, and camp chores are planned (`docs/CHORES.md`). Local only.
Called MenuTools until 0.2.1 (renamed 2026-12-20 at the user's request: it is
no longer only about menus; HunterTools covers missions and the hunter).

## Faster menus

While a menu is on screen (quest counter, quest board, start menu, equipment
box, filters, ...) its animations run faster, x3 by default, and so do the
camera pans at the quest counter and around NPCs. Everything goes back to
normal speed when the last menu closes.

Settings are in the F9 menu, section "Camp": on/off, speed (x1 to x8),
camera pans too, during quests too. They are kept in
`%APPDATA%\CampTools\settings.json`.

How it works: the game updates its objects on 32 "move lines", each with a
speed factor (normally 1). All menus share one line, the interpolating camera
has its own. While a menu is shown (its unit's "shown" flag), CampTools raises
both factors and sets them back to 1 afterwards. The lines are found by what
they hold, and the line type is checked by name before anything is written.
The menu line also carries HUD parts and some visual effects, so while a menu
is open those run faster too.

The game log (`nativePC\plugins\CSharp\Loader\SharpPluginLoader.log`) gets a
`[CampTools] Menus open: ...` line each time the set of open menus changes.

## Planned

- Bulk-delete investigations by criteria, with a preview and a save copy.
- Alphabetical (searchable) skill list for decoration sorting and filters.
- Camp chores between missions: Argosy, Safari, botany (with "sol humide"), Vaporium, resupply, keeping 500 of every bag and item-set item and their recipe ingredients. Plan in `docs/CHORES.md`.
- (Done in 0.2.0: the quest-counter zoom.)

## Build

`Build.cmd` builds with the local .NET 8 SDK in `.tools\dotnet` (copied from
HunterTools' toolchain; git-ignored), runs the offline checks and stages
`artifacts\package\nativePC\plugins\CSharp\CampTools\CampTools.dll` with
`artifacts\package\manifest.json`. Compile references are in
`vendor\spl-2.0.0` (hashes in `references.lock.json`; not shipped).

## Status

### 0.3.3 (2026-12-20, not tried in game)

- Keep Poogie still: frozen right where it spawns (the user's ask). With
  0.3.2 Poogie "moved up to me then froze": it was found up to 2 s late and
  then waited up to 5 s, and the loader's animation hook never fired for it,
  so the idle-animation swap fell back to the pause. Now it is looked for
  every 250 ms outside quests and held the moment it is found (position,
  collision position, animation paused). The animation swap is removed.

### 0.3.2 (2026-12-20, installed 2026-12-20: Poogie ran up to the hunter, then froze)

- Keep Poogie still: 0.3.1 never held Poogie ("Moves around"; no Poogie line
  in the log, so found-but-never-still and not-found looked the same). It now
  logs "Poogie found on line N", counts Poogie as standing when it moved less
  than 15 in half a second (sampled every 250 ms), and holds it anyway after
  5 s. (0.3.1 did hold it, about 14 s after the user's "Moves around".)
- Keep Poogie still, no frozen pose: 0.3.1's paused animation left Poogie
  "frozen in an odd pose". The animation it plays while standing is learned
  from the loader's animation hook, and while it is held every other
  animation it starts is replaced by that one, so it idles naturally. It is
  paused only if no standing animation was seen.

### 0.3.1 (2026-12-20, installed 2026-12-20: no pause before the book; Poogie still moved around)

From the user's test of 0.3.0:
- "Keep Poogie still" replaces "Send Poogie away" (same setting, on by
  default): 0.3.0's position write under the floor left Poogie visible,
  pinned and running on the spot; the user asked to keep it around, standing
  still. Once it stands still for a second, its position and collision
  position (SharpPluginLoader's Model +0xA50, used only if near the position)
  are held and its animation is paused with the loader's speed lock (Model
  +0x468, class name checked). Untick to let it go.
- NPC talks: l'assistante's book menu came after a pause once the faster talk
  ended. The NPCs' own logic lines (uNpcVillage, uAINpcVillage; lines with no
  hunter, monster or Palico) now get the same speed while an NPC camera counts
  as a menu. Logged as "NPC logic on lines ...".

### 0.3.0 (2026-12-20, installed and tried in game 2026-12-20: Poogie gone, quest-board zoom and NPC talks faster)

- Renamed from MenuTools: plugin folder `nativePC\plugins\CSharp\CampTools`,
  F9 section "Camp", settings in `%APPDATA%\CampTools\settings.json`
  (MenuTools' settings are taken over on the first start).
- Everything below from 0.2.1, which was never released under the old name.
- Not tried in game.

### 0.2.1 (2026-12-20, built as MenuTools, folded into 0.3.0)

- Looks for the main camera every 2 s until it is found: 0.2.0 looked once,
  at the title screen, before the camera exists ("main camera not found" in
  the log), so the quest-counter zoom stayed slow.
- "NPC talks too" (on by default): outside quests, the camera the game adds
  when you talk to an NPC counts as an open menu, so the talk's opening (about
  5 s with no menu, recorded with l'assistante) plays faster.
- "Send Poogie away" (on by default): Poogie is held far under the floor so
  it cannot stand on the quest board and take the interaction; unticking puts
  it back where it was.
- Not tried in game.

### 0.2.0 (2026-12-20, installed 2026-12-20: main camera never found)

- The zoom after "New quest" / "Join" at the quest counter runs faster too:
  it is played by the main camera (uMhCamera), on a line of its own with armour
  models and scoutflies (found with the workspace watcher). That line is sped
  with the menus while it holds no hunter, monster or Palico ("Camera pans too"
  covers it).
- Not tried in game.

### 0.1.0 (2026-12-19, tried: "It was faster, that's good")

- Faster menus and camera pans while a menu is open.
- Tried live before building: line factor x3 on the menu and camera lines for
  3 minutes from an outside script; the user found the menus faster.
- Not tried in game as a plugin: menu detection (which menus count), the
  camera line search, during-quests option, restore on close and on unload.
