# Camp chores (planned, 2026-12-20)

The user asked for MenuTools to do the chores of the hub between missions by
itself. Their game is in French and they only know the French names, so this
file gives the French name first.

## Chores

| French | English | What the mod does |
| --- | --- | --- |
| Argosy (commerce) | Argosy trade | Buy the items that are short (see Stocks). |
| Safari des Pillards | Tailraider Safari | Collect the results and send the expedition again. |
| Centre de botanique | Botanical Research | Collect the harvest and replant to keep stocks up (switch crops by need). Keep the fertilisers (engrais) going. "Sol humide" adds 5 days to the other fertilisers, so they never run out. |
| Vaporium | Steamworks | Use the fuel and collect the rewards. |
| Ravitaillement | Resupply | Item box -> inventory -> apply the item set, to refill the bag. |
| (others) | | Anything else in the hub between missions: to list with the user (for example the canteen meal). |

## Stocks

- Default, nothing to set: keep a stock of every item that the bag or the
  item sets use, and of every ingredient of their combinations, recursively
  (potion -> herb + honey...).
- Target 500 of each (whole numbers; the user's figure), with a detailed
  per-item setting for those who want one.
- Botany crops and Argosy purchases are chosen by what is furthest below its
  target.

## Rules

- Changes the save: show what it will do, ask in game (one confirmation for
  the whole round of chores, with a "don't ask again this session" option to
  decide with the user), and copy the save first (AGENTS.md).
- Use the game's own actions (the functions its menus call) so the game's
  limits and costs apply; write save fields directly only where no such
  function exists, and say so.
- Single player only; never while a quest runs.

## How the data is found

The workspace watcher (`MonsterHunterWorld-Mods\tools\watch`, rule `save`)
logs every change in the loaded save slot. The user does each chore once by
hand in single player and presses Scroll Lock after it; the log then shows
which save fields that chore changed. Known from SharpPluginLoader's
`UserData`: item pouch +0x38080, item sets +0x738 (120 x 0x768), item record
`{vtable, id, count}` 0x10 bytes.
