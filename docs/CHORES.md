# Camp chores (planned, 2026-12-20)

The user asked for CampTools to do the chores of the hub between missions by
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
| Cantine | Canteen | Eat, optionally with a meal ticket, for everyone or just the hunter (user's choice each time, or a setting). |
| Bestiaire | Hunter's notes | Open the new entries so their notifications go away. |
| Intendance | (requests and deliveries) | Hand in the requests and deliveries that are ready. |
| Tickets d'alchimie | (alchemy tickets) | Use them. |
| (others) | | Anything else the user adds. |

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

## Findings (watcher `save` rule, offsets in cUserData)

- 2026-12-20 20:01, botany harvest collected ("Plant" menu): the harvest box
  is 0x10-byte slots of `{id, count, ?, ?}` from about +0x1030C0 (here
  4 kinds repeated: 49 x8, 42 x8, 101 x50, 50 x6), all set to 0; the item box
  counts went up at +0x38CD4 (249 -> 289), +0x38CE4 (60 -> 90), +0x38F04
  (274 -> 314), +0x38FD4 (1550 -> 1800), so item box entries look like
  `{id, count}` 8 bytes apart, count at +4. To confirm with item ids.
- The watcher labelled these "equipment box": its area table is too wide
  there (to fix).
- 20:02:06, one crop changed: +0x103050 101 -> 34 (a plot's crop item id;
  plots near +0x103050).
- 20:02:26, a fertiliser used (one confirmation): +0x98 research points
  155235 -> 154935 (-300; zenny is +0x94), +0x103074/84/94/A4 8 -> 9 (one
  field per 0x10 slot, four slots), +0x103410 0 -> 1. The user confirmed it
  was the sol humide, the only item used: so the four fields are probably the
  four fertilisers' remaining time (in quests?), +1 each, and +0x103410 a
  count of sol humide uses. A plain engrais does not need recording: the user always keeps sol
  humide going, so the other engrais never run out (2026-12-20); auto-botany
  only has to add sol humide.
- 20:02:51-57, Vaporium ("Steam" menu), fuel used 4 times: +0x102FDC fuel
  383 -> 283 -> 183 -> 83 -> 0 (100 a use), +0x102FE0 20 -> 3 at the last use,
  +0x102FE4 a counter in the low byte (0x640000FC -> ...0x120, +6/+12 a use).
  Rewards went to the item box: +0x3A544 +10 twice, +0x3C6E4 +10, and a new
  entry at +0x3CB90 `{2686, 10}`: the item box is `{id, count}` pairs, 8
  bytes, somewhere from +0x38xxx to past +0x3CB90.
- 20:04:03, Ravitaillement (BoxItemMySet, apply a set): no pouch count
  changed (the pouch was probably full already); a list at +0xEDF68 was
  rewritten (`{id, count}`-like pairs shifted by one entry, e.g. 851/25,
  1004/120, 1008/60): unknown, perhaps a recent-items list. To redo with a
  set that really refills.
- 20:04:32-35, the user's extra chore: the canteen meal (menus Kitchen00,
  Kitchen01, KitchenInfo): zenny +0x94 -150; nothing else in the save (the
  meal's effect lives outside the save). Auto-meal will need the game's own
  "eat" call, not a save field.
- 20:04:24, unknown small change before that (menus only CommonButtonAssign):
  +0xF60E8 3 -> 4 and +0xF62E8 float 45 -> 80.
- 20:17:31, canteen meal with a ticket for everyone: the ticket was used at
  the first choice ("for everyone", CommonSelectWindow under Kitchen00): item
  box +0x3C594 181 -> 180 (the ticket's count); no zenny spent this time.
- 20:17:14, quest return (Reward menu) for reference: +0x10265C +10 (a
  points total?), +0x102718 4 -> 3, counters near +0x148558 +1 each
  (hunt/quest counts?), a float block near +0xF62A8 changed.
- 20:18:11-21, alchemy ("Maka" menu, NumSelectPouch for the count): 10
  tickets used at once: item box entry +0x3CB90 `{2686, 10}` cleared (so 2686
  is the alchemy ticket the Vaporium gave), then rewards collected
  (RewardsList): counts at +0x3F304..+0x3F734 went up by 1-2 (8 kinds): that
  range of the box holds the alchemy results (decorations? to check by id).
- 2026-12-20 22:02:51-22:03:27, Safari ("Expedition" menu), collected and
  sent again (one quest after the last send):
  - Opening it with results ready: the result entries at +0x104A08 (0x48
    apart, 5 here: `30000`, a count, `773`, three ids..., all set to
    -1/0), and +0x103508/+0x103A48/+0x103F88 0 -> 13/13/12 (per-member
    counters?).
  - Collecting (22:02:55, RewardsList): 11 item box counts went up
    (+0x38C84 ... +0x3B6D4), +0x1049F8 0 -> 7847407 (a time or id).
  - Closing (22:03:01): the expedition block from +0x1044B8 to about
    +0x104800 was cleared (it holds the members: Palico names as ASCII
    near +0x104510, +0x104574, +0x1045B4) and +0x1034DC 5 -> 65535.
  - Sending again (22:03:25, after a CommonSelectWindow confirm): research
    points +0x98 -900, +0x1034DC 65535 -> 0, the block from +0x1044B8
    written again (destination/members; +0x1044B8..C8 = 1, 6, 10, 6, 13).
  - So auto-safari is: results present (+0x104A08 != -1), collect, send
    with the same setup; the send costs research points. The game's own
    calls are still to find (writing these fields directly is not planned).

