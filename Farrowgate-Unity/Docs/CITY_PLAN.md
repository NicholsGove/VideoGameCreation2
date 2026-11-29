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
| 3 | Shops and services: General Store, Farmer's Market, Bank, Travelling Merchant, Blacksmith, Gunsmith (Dee), Carpenter, Tailor, Enchanter, Jeweller, Tavern and Inn, Clinic, Post Office, Fishing Hut, Adventurer's Guild, Bounty Office, Training Grounds, Library, Magic Academy, Alchemist, Town Hall | |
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
  - The doors do not open, and the shops do not trade (Phase 3).
  - There are no interiors or named residents with days of their own (Phase 4).
  - The townsfolk walk fixed routes.
  - A save made in town resumes at the farm (Phase 8).
