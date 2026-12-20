# Camp chores (planned, 2026-12-20)

The user asked for CampTools to do the chores of the hub between missions by
itself. Their game is in French and they only know the French names, so this
file gives the French name first.

## Goal and design (the user's direction, 2026-12-20)

CampTools is for anyone, in any game state (some, all or no fertilisers
running, any crops, any unlocks), not tuned to one player's habits. The goal
is one: **keep stocks up**. Every chore is a source of items, and a planner
decides what to do from the deficits against the stock targets.

### Stock targets

- Default, nothing to set: every item the bag or the item sets use, and every
  ingredient of their combinations, recursively (potion -> herb + honey...).
- Target 500 of each (whole numbers; the user's figure), capped by what the
  game allows; a per-item setting for those who want one.
- Deficit = target - (item box + bag). Items the bag and sets use weigh more
  than intermediate ingredients.

### Sources (each one a chore)

| French | English | Gives | Costs |
| --- | --- | --- | --- |
| Liste de combinaisons (?) | Crafting (item combinations) | the combined item | ingredients |
| Boutique / provisions (?) | Provisions shop | shop items | zenny |
| Centre de botanique | Botanical Research | crops (one item per plot) | fertilisers, time (quests) |
| Argosy (commerce) | Argosy trade | the items it offers this visit | research points |
| Safari des Pillards | Tailraider Safari | items by destination and target | research points (900 seen) |
| Vaporium | Steamworks | random rewards, alchemy tickets | fuel |
| Tickets d'alchimie / fusion (?) | Alchemy, melding | chosen items | tickets, melding points |
| Ravitaillement | Resupply | the bag refilled from the box | box stock |

After each quest (the user's ask, 2026-12-20): settings to Take all or Sell
all on the reward screen automatically, and to identify automatically (what
"identify" covers is being recorded). Planned through the reward screen's own
actions, so the game's rules (box full, prices) apply; a notice says what was
done. Sell all is off by default and, being irreversible, asks in game once
per session before its first use.

Other hub chores, not stock sources but part of the round: Cantine (eat,
optionally with a meal ticket, for everyone or just the hunter: a setting),
Bestiaire (open new entries), Intendance (hand in ready requests and
deliveries).

### The round (back in the hub, single player, after one confirmation)

1. Collect everything waiting: harvest, Safari results, Argosy deliveries,
   Vaporium rewards, finished alchemy.
2. Craft: for each deficit item with a recipe, by weight, craft as many as
   the ingredients allow (ingredients that are themselves bag/set items keep
   their own floor). Repeat until nothing more can be crafted.
3. Work out the raw materials still missing (recursively through recipes),
   then fill them from the cheapest source that has them:
   - Shop: buy, within a zenny budget setting.
   - Botany: give each plot the growable material with the largest deficit
     (keep a plot as it is when its crop is still among the most needed, so
     harvests are not lost); keep each fertiliser running that the player
     owns or can buy (growth, quantity, sol humide...), whatever is running
     now, adding one when it has few days left.
   - Argosy: buy the offered items with a deficit, within a points budget.
   - Safari: send it again; when it allows a choice, the destination and
     target whose drops cover the largest deficits.
   - Vaporium: use the fuel. Alchemy: use tickets on deficit items.
4. Resupply the bag (apply the item set), craft again if the box changed.
5. Show what was done; anything that could not be done (not enough zenny,
   not unlocked) is listed, not guessed around.

Data still to find: each chore's game function (so the game's own limits and
costs apply), the recipe table and shop list (read from the game's data at
run time, never shipped), fertiliser types and their remaining days, which
plots grow what.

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
  count of sol humide uses. A plain engrais is still to record: adding one even while it runs (it
  adds time), to see each fertiliser's field.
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
- 22:03:41, harvest again: harvest slots +0x1030C0.. `{49,8} {42,8} {34,8}
  {50,6}` zeroed; item box +0x38FE0 0 -> `{34, 8}`, a new entry for the new
  crop 34: item box entries are `{id, count}` 8 bytes, confirmed.
- 22:29:01, a plain engrais (not sol humide), added while running: research
  points +0x98 -125, +0x103074 8 -> 9 (only the first of the four 0x10 slots),
  +0x103410 0 -> 1. With the sol humide (-300, all four slots +1), this makes
  the four slots at +0x103074 + 0x10*k each fertiliser's remaining time, the
  sol humide adding to all of them; +0x103410 is probably "a fertiliser was
  added today". Fertilisers are bought with research points, not items.
  The user then said it was the 1st line of the engrais list: slot k at
  +0x103074 + 0x10*k is probably line k+1 of that list.
- 22:29:27, crafting from the item box ("ItemMake", "ItemMakeList", count in
  "NumSelectPouch"): 96 made at once from a one-ingredient recipe: item box
  entry +0x38CE0 `{50, 96}` became `{0, 0}` (an entry that reaches 0 is
  cleared, id included) and +0x38D84 544 -> 640 (+96). No zenny, no other
  field: crafting only moves item box counts, so the game's craft function
  (or the recipe table and the box) is all auto-craft needs.
- 22:31:14, provisions shop ("ItemShop", count in "NumSelectPrice"): 4000
  of one item bought at once for 8000 zenny (2 each): zenny +0x94 -8000,
  item box +0x396E4 1993 -> 5993. Nothing else in the save. The box holds
  more than 1000 of an item (5993 here), so 500-per-item targets fit.
- 22:32:41, Ravitaillement redone after a mission (BoxItemMySet, confirm in
  CommonSelectWindow): applying the set moves items both ways between the
  bag and the box to match the set: bag slot at +0x3808C (count) 1 -> 2 with
  the box entry +0x38A34 153 -> 152; the bag slot at +0x381E8 `{101, 20}`
  (not in the set) emptied and the box +0x38FD4 1800 -> 1820 (item 101).
  Bag slots are 0x10 apart from +0x38080 (id at +8, count at +0xC, per
  SharpPluginLoader's item record). The list at +0xEDF68 was rewritten again
  (`{id, count}`-like pairs shifting by one: 851/25, 1004/120, 1008/60,
  1005/80, 20, 14...): still unknown (a shortcut or radial list? the
  RingShortcutEditor menu opened right after).
- The user answered "Not now" for alchemy/melding at 22:31 (it comes back
  later in the list).
- 22:47:56-22:48:15, quest reward screen, Take all: "Reward" shows at
  22:47:56 while the quest still counts as running (DevGuide's inQuest is
  true there; the quest ends at 22:48:22). On arrival the pouches' quest
  items (ammo, materials) are emptied and a list at +0xEDFF4 shifts. "Take
  all" (22:48:13, "RewardsList" opens, 22:48:15 applied): 7 item box counts
  go up (+0x38D34 ... +0x3BAA4, +1 to +3 each); then the quest is settled:
  zenny +0x94 +14400, +0x9C +600 (hunter points?), +0x90 98 -> 99 (rank or
  quest count?), +0x10265C +750, and the float block near +0xF62A8 again.
  So auto Take all = act at the "Reward" menu, which needs the screen's own
  action (its key or the game function), still to find.
- 22:51:32-22:51:40, reward screen, Sell all (clicked, then a
  CommonSelectWindow confirm): on arrival the pouches' quest items were
  emptied and 5 item box counts went up (+0x3A484 ... +0x3C314, items that
  go to the box whatever is chosen); after the confirm no other box count
  changed and zenny +0x94 rose by 61700 together with the quest settlement
  (+0x9C +800, +0x10265C +800): the sale is paid in zenny with the reward.
- What the user identifies after quests: joyaux (decorations), 2026-12-20.
- 22:59:36-23:00:06, reward screen with joyaux identified (user, in chat):
  on arrival 9 box counts rose (+0x3B644 ... +0x3C974); at 22:59:47 a large
  change (harvest countdowns, research points +320, 250+ values) whose tail
  the watcher cut at 80 lines; nothing else until the quest ended. So the
  identification is either in the cut lines or not written before the
  screen closes. The watcher now keeps full lists in logs\save-*.txt; the
  guide asks to wait 3 s before identifying next time.

