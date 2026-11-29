# Farrowgate: village, outer city and inner city (plan, 29 November 2026)

The brief is the "Village, Outer City & Inner City Expansion" prompt. This file is the audit it asks for, the plan, and the record of each phase as it is done.

## 1. Audit: what the game is built from

- **The world is 2D, top-down pixel art**, drawn by the game's own renderer into a 480x270 picture. There are no Unity scenes, prefabs or 3D models.
  - "Modular environment assets, lighting and shadows" therefore means:
    - tiles and props drawn by the art tool (`Tools/artgen`, Python);
    - the existing day and night tint, lamp lights and baked prop shadows.
- **Maps** are `MapBase` subclasses (`Core/World`), each a tile grid with props, decor, entities and physics:
  - `Home` is the farm (44x32 tiles);
  - `Floor` is a floor of the Cuttings.
  - `Game.LoadMap(kind)` builds one whole map at a time, behind a short fade (`Transition`).
- **Collision** comes from static rectangles:
  - the map edges are made solid by `BaseSetup`;
  - props in `Prop.Solid` get footprints;
  - the `landmark` prop kind takes any sprite with its own footprint.
- **NPCs**:
  - `Npc` (in `Props.cs`) gets its look, hourly schedule, trust-tiered talk and quest from `data/npcs.json`.
  - Today there is one, Dee, who walks in a straight line between named spots.
- **Shops** are data-driven (`data/shop.json`): buy lists, upgrades and trust discounts, shown in `ShopPanel`.
- **Already in place:**
  - the day clock and new days, money (tallies), items and inventory, recipes and the forge;
  - farming, quests, the journal and achievements;
  - classes and powers, bosses, saves with backups, and the music director.
- **Saves always resume at the farm.** The farm's layout and buildings are in the save (`W.buildings`, `W.farm`).
- **"Not in a dungeon" was treated as "at the farm"** by several checks (build mode, respec and others). A town breaks that, so `Game.AtFarm` is added and used where the farm itself is meant.

## 2. How the brief maps onto this game

| Brief | Here |
|---|---|
| Physically connected world, no teleporting | Maps joined at their edges. The road leaves the farm's east hedge, and walking off the end of one map walks onto the next, at the matching point, behind a short fade. |
| Unity scenes and streaming | One map is loaded at a time (they are small and build in milliseconds). Every map's state that matters is in the save. |
| 3D buildings with interiors | Pixel-art buildings drawn by the art tool. A door leads into a small interior map of its own, with its own layout. |
| NPC navigation | A tile path-finder over each map's walkable cells, so NPCs follow roads and go through doors instead of walking through walls. |
| Auction house (future multiplayer) | Only built when it does something real: offline, its bids come from NPC traders. Otherwise it is left out, never shown as a fake. |
| Mounts | Need riding animations for every body. They are a later, separate piece of work; the stables are planned, not promised in Phase 3. |

## 3. Phases

| Phase | What | Status |
|---|---|---|
| 1 | The farm's east exit, the Farrow Road (terrain, a stream and bridge, signposts, travellers), Farrowgate's walls, gates, streets, market square and district layout, and the map-to-map connections | Done |
| 2 | Farrowgate's buildings: five districts in their own styles, with doors | Done (exteriors; the doors open in Phases 3 and 4) |
| 3 | Shops and services: General Store, Farmer's Market, Bank, Travelling Merchant, Blacksmith, Gunsmith, Carpenter, Tailor, Enchanter, Jeweller, Tavern and Inn, Clinic, Post Office, Fishing Hut, Adventurer's Guild, Bounty Office, Training Grounds, Library, Magic Academy, Alchemist, Town Hall | Done (counters; walk-in interiors come with Phase 4) |
| 4 | House interiors, named residents with homes, jobs, schedules, path-finding and dialogue | |
| 5 | The Northern Forest, the Golden Gates, their guards and the "Prove Your Worth" quest, with the gates opening | |
| 6 | The Grand Capital: its districts, upgraded services, the palace (closed until the story allows) | |
| 7 | Economy: restocking, supply and demand, merchant relationships, and village development | |
| 8 | Saves for all of it, resuming where the player was, performance and a full test pass | |

Every phase ends with the full test run, screenshots looked at, and a note here of what was done and what was not.

## Phase 1 and 2 record (29 November 2026)

- **Maps:**
  - `World/Road.cs` (84x30 tiles) and `World/Town.cs` (72x58), on the shared `OpenMap` base in `World/Settlement.cs`.
  - Map edges can have gaps (`EdgeGap`), and walking out of one carries the player on (`MapExit`, `Game.WalkTo`).
  - The farm's east hedge has one gap; the road has two, west and north; the town has one, its south gate.
- **People and things:**
  - `Traveller`: walks a route and says a line when spoken to. The gate guards are travellers with one post, so they stay put.
  - `Signpost`, `StreetLamp` (lit from dusk) and `TownBuilding`.
  - A `TownBuilding` has its own art, lit windows at night, chimney smoke and a solid footprint, and its sign is read at the door.
- **The town:** 27 buildings in five districts.
  - Every building's name and trade is in `Town.Buildings`.
  - Its art is drawn by the generator in `Tools/artgen/packs/town.py`, sized to its plot.
  - There is also a training yard, a pond with the fishing hut, community fields, the market square with its fountain and stalls, and lamps along the avenues.
- **At the farm only:** build mode, the farming tools and the farm's workrooms (`Game.AtFarm`).
- **Tests:** `Tests/WorldTests.cs`, 8 tests.
  - The connections both ways, the roads being open, the bridge and the stream, the farm-only rules, and the people.
  - Every building stands on its own plot, none overlaps a street, and every door has open ground in front.
  - Day and night drawing.
- **Without the Unity editor:** `Tools/corerun` compiles the core with the C# compiler and .NET runtime inside Unity.
  - `run.ps1` runs every test and the smoke play-through.
  - `run.ps1 -Shots <folder>` writes pictures of the road and town, painted by `paint.py` from the frames the game builds.
  - It is used while the editor's licence cannot be renewed.
- **Not yet:**
  - The doors do not open, and the shops do not trade (Phase 3, now done: see below).
  - There are no interiors or named residents with days of their own (Phase 4).
  - The townsfolk walk fixed routes.
  - A save made in town resumes at the farm (Phase 8).

## Phase 3 record (30 November 2026)

A trade's door opens its counter: the keeper's name and words, and what can be done there. Every counter is built on a system the game already had; nothing is a second copy of one.

- **Data:** `data/services.json` holds:
  - each trade's keeper, opening hours and kind;
  - the tavern's talk, the library's books and the contract boards;
  - the fish and the pedlar's pool.
  - Shop stock is in `shop.json`, the alchemist's recipes in `recipes.d/alchemy.json` and the fish in `items.d/fish.json`.
- **Code:**
  - `Game/Services.cs`: the counters, opening hours, the bank, the inn, the clinic, the Academy, the post and the pedlar.
  - `Game/Contracts.cs`: the Guild and Bounty boards.
  - `Game/TownState.cs`: what the town remembers, saved with the world.
  - `Ui/TownPanels.cs`: the bank, the boards, the library, curse-lifting, parcels and fishing.
- **Opening hours:** most trades close in the evening; a closed door says when it opens. The tavern and the clinic never shut.
- **The trades:**

| Building | What it does |
|---|---|
| General Store | Seeds, bandages, ammunition, herbs, wood. Buys materials, produce, consumables, ammunition and seeds. |
| Farmers' Market Hall | Cheaper seeds. Buys produce only, at 30% over value, and half again for the produce the town wants that day (it changes daily). |
| Bank | Deposit and withdraw. 2% interest each morning, up to 40 a day. |
| Town Hall | The notice board: every trade's hours, whether it is open now, and the pedlar's next day. |
| Adventurers' Guild | Three kill contracts a week, picked for how deep the player has gone. Two held at once; only kills after taking count. Pays tallies and experience, with ranks from Copper to Gold. |
| Bounty Office | Mini-boss bounties and keepers already beaten, beaten again. Ranks too. |
| Training Grounds | Two training dummies (the farm's `TrainingDummy`) that show damage per second. |
| Hallam Library | Six books; the first reading of each teaches experience. The Bestiary can be read here. |
| Academy | One lesson a day: a quarter of the next level's experience, priced by level. |
| Mother Sorrel's | Herbs, glowcaps, resin, potions. Buys materials at 15% over. An alchemy bench with four recipes. |
| Anvil and Ember | Melee weapons by floor reached, metals, armour and melee upgrades. The forge, for 20 tallies a craft. |
| Brannoch's Arms | Guns by floor reached, bulk ammunition. Gun upgrades to tier 4 (Dee stops at 2). |
| Oakhart and Daughters | Timber, stone, fibre and resin by the bundle. Buys materials. |
| Thimble and Thread | The fieldhand clothes, hide and fibre. Buys hide, fibre and silk. |
| The Gilded Rune | The farm's enchanting table, for a 30-tally fee. |
| Corwen's Gems | Charms, by floor reached. |
| The Gilded Furrow | A room (sleeps to the next morning, in town), a hot meal (full health) and a rumour. |
| Clinic | Treatment at a tally for every 3 health missing. Curse-lifting at the usual price plus 50. Bandages and medkits. |
| Post Office | A stack sent home to the farm's storage for 3 tallies. |
| Fishing Hut and pond | A rod for 60, and fish cast from the jetty. Perch and reedfin bite by day, carp at dawn and dusk, eels at night. The hut buys fish at 30% over. |
| The pedlar | A stall in the square every third day: five things from her pool, for what the player has reached, at 40% over the list price. |

- **Changes to existing systems:**
  - `ShopPanel` takes any shop in `shop.json`. A shop may have stock that opens by floor, say what it buys and pay over value by type. Its upgrade tab only shows what the shop offers.
  - Dee's shop is unchanged, and only buying from Dee counts as buying from her.
  - `CraftPanel` can charge a bench fee.
  - Enchanting and curse-lifting also work at their town counters (`Game.Counter`); everywhere else in town they still say no.
- **Tests:** `Tests/ServiceTests.cs`, 11 tests.
  - The data is real.
  - Every door in and out of hours, and every counter button.
  - Shops, the bank, contracts, the inn, clinic and Academy, enchanting and curse-lifting.
  - Benches, post and library, fishing, the pedlar and dummies.
  - Saving.
  - The old-save test checks a save without the town loads with an empty account.
  - Result: 148 tests and 106 smoke checks pass, run through `Tools/corerun`.
- **Not yet:**
  - **Walk-in interiors and named residents with schedules are Phase 4.** The keepers are named at their counters but are not yet people in the street.
  - **Restocking, supply and demand and merchant relationships are Phase 7.** Today the stock does not run out, and trust discounts are Dee's alone.
  - **Some buildings have no trade.** The stables, the glasshouse, the barn and the houses only have a sign, and the stables sign says plainly that no horses are for hire (mounts are planned, not built).
  - **There is no Auction House.** It was left out rather than shown as a fake.
