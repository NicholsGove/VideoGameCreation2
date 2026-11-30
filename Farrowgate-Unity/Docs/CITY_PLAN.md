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
- **Saves always resumed at the farm** (until Phase 8). The farm's layout and buildings are in the save (`W.buildings`, `W.farm`).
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
| 4 | House interiors, named residents with homes, jobs, schedules, path-finding and dialogue | Done |
| 5 | The Northern Forest, the Golden Gates, their guards and the "Prove Your Worth" quest, with the gates opening | Done |
| 6 | The Grand Capital: its districts, upgraded services, the palace (closed until the story allows) | Done |
| 7 | Economy: restocking, supply and demand, merchant relationships, and village development | Done |
| 8 | Saves for all of it, resuming where the player was, performance and a full test pass | Done |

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
  - **Walk-in interiors and named residents with schedules are Phase 4** (now done: see below).
  - **Restocking, supply and demand and merchant relationships are Phase 7.** Today the stock does not run out, and trust discounts are Dee's alone.
  - **Some buildings have no trade.** The stables, the glasshouse, the barn and the houses only had a sign (Phase 4 gives each a room and the people who live or work there), and the stables sign says plainly that no horses are for hire (mounts are planned, not built).
  - **There is no Auction House.** It was left out rather than shown as a fake.

## Phase 4 record (30 November 2026)

Every building in Farrowgate has a room to walk into, and the town has 27 named people, each with a home, a job and a day of their own. They are the game's existing NPCs (the same `Npc`, `npcs.json` format, trust and `DialoguePanel` as Dee), not a second system.

- **Data:**
  - `data/interiors.json`: each room's size, floor, wall, furniture, and the spots people use (the keeper's place behind the counter, work places, seats). Each piece of furniture has its footprint, and the fires, candles, the cauldron and the rune table their light.
  - `data/npcs.d/townsfolk.json`: the townsfolk in the `npcs.json` format, with three new fields: `where` ("town"), `home` and `keeps` (the trade they keep). Each has a look, a whole day of schedule, trust levels with talk at each, and words off duty.
  - Every trade's keeper (named in `services.json`) is one of them. Five of them are the walkers who used to cross the town on fixed routes (Wren, Osric, Bea, Hollis, Marta), now with names, homes and jobs; their old lines are kept.
- **Code:**
  - `World/Interior.cs`: the room as a map of its own, entered through the building's door and left by it. It is lit from inside (warm by day, lamp-lit at night), with windows that show the day outside.
  - `World/PathGrid.cs`: finding a way on foot (A* on the map's tiles, then pulled straight), for the town and every room.
  - `World/Props.cs`: `Npc` takes either a list of spots (the farm, unchanged) or a host map (the town, a room). In Farrowgate, a spot can be a building: they walk to its door and go in, and come out of it again when their day moves on.
  - `World/Town.cs`: the townsfolk, the places out of doors their days take them (the square, the market stalls, the fields, the pond, the training yard, the east lanes), and arriving on a building's step when coming out of it.
  - `World/Settlement.cs`: a building's door leads inside. A trade's door opens in its hours. A home's opens while someone there is awake ("Knock" otherwise, and it says whether they are asleep or out).
  - `Ui/Panels.cs`, `Game/Services.cs`: speaking to a keeper at work opens their counter, with "Talk with ..." first. Off duty, or anyone else, opens the talk: first words on meeting, then talk by trust, raised once a day and saved like Dee's.
  - `World/MapBase.cs`: one new hook, `Ambient()`, so a room can have its own light.
  - Art: `Tools/artgen/packs/interiors.py` draws 4 floors, 4 walls, and 44 pieces of furniture (some animated: fires, the forge, the cauldron, the rune table, the horses).
- **Changes to existing behaviour:**
  - A trade's door no longer opens its counter directly. The player walks in and speaks to the keeper, which opens the same counter.
  - The inn's room now wakes the player at the inn.
  - The four tests that used a door as a counter now walk in and speak to the keeper.
  - Dee and the farm are unchanged: she keeps her own spots, walks straight to them, and keeps her trade and requests. The trust label now counts each person's own levels (Dee's is still 3).
- **Tests:** `Tests/TownsfolkTests.cs`, 6 tests.
  - Every person has a real home and a whole day in real places, with talk at every trust level. Every keeper is at their counter for all of their trade's hours. Every building is somebody's home or work.
  - Every room has its art and draws by day and night, and every spot in it is clear and reached from the door. Walking out of the door is the street.
  - Every door and outdoor place is reached on foot from the gate. A tick of the town at its busiest hour costs about 0.02 ms.
  - People come out of their doors, walk across town without passing through walls, and go in where they are going. Strollers move on, and a night slept through puts everyone where the morning has them.
  - A keeper serves in hours and walks out when the trade shuts; off duty they just talk. Homes open only to someone awake.
  - First words, trust once a day, kept in the save. Dee is still the farm's own, and no townsfolk are on the farm.
  - Result: 154 tests and 106 smoke checks pass, run through `Tools/corerun`. Pictures were taken of the rooms and streets (`run.ps1 -Shots`, shots r01 to r12) and looked at.
- **Not yet:**
  - ~~Positions while away are not simulated.~~ Done after the first commit: arriving while someone is on their way finds them part-way along it (`Npc.MidWalk`), and a room they are heading for stays empty until the streets would bring them to its door (`INpcHost.Lead`). Tested by `townsfolk: arriving while someone is on their way...`; 155 tests pass.
  - **People stand rather than sit or lie down.** There is no sitting or sleeping pose in the character art; sleepers are out of sight.
  - **The gate guards are still the two posted travellers.** They belong with the gates in Phase 5.
  - **The two keepers who never close (Mags at the inn, Dr. Moore at the clinic) are always at work.** Their lines say so.
  - **Gifts, friendship events and merchant discounts from trust are Phase 7.**
  - **A save made indoors resumes at the farm**, like a save in town (Phase 8).
  - **Not tried in the Unity editor or a built copy**, because the editor's licence still needs renewing.

## Phase 5 record (30 November 2026)

The way north. The world is now one walk end to end: the farm's east hedge, the Farrow Road, Farrowgate (in at the south gate, out at the new north gate), the Northern Forest, and the Golden Gates at its far end.

- **Farrowgate's north gate** (`World/Town.cs`): a gap in the north wall at the top of the main avenue, with its gatehouse and a signpost.
- **The Northern Forest** (`World/Forest.cs`, 48x64 tiles):
  - A winding trail from the town to the gates, over a stream crossed only at its bridge.
  - Dense pines, great oaks, birches, ferns, mushrooms (some glowing at night), flowers, berry bushes, logs, stumps and mossy rocks.
  - Light through the canopy by day; fireflies, glowing mushrooms and the gates' lamps and braziers by night.
  - Deer and rabbits that graze near their own spot and move away from the player; birds crossing the sky. A pilgrim and a courier walk the trail.
  - Six forage spots (herbs, glowcaps, resin), each picked once a day; the day is saved (`TownState.forage`).
  - A hidden glade, reached between the trees with no trail to show it, and a small cave. Each has a chest found once (saved as a flag).
- **The Golden Gates:**
  - Golden leaves in a marble gatehouse, with pillars and the royal crest, set in a white marble wall that runs the width of the forest.
  - Towers at either side and at each end. Statues, braziers, banners and topiaries, a garden court, and blue royal lamps along a marble road.
  - Beyond the wall is white stone and the capital's own towers. As the player comes up to the gates the view lifts to take them in.
  - Two guards posted before the gates and a third walking the wall, all in the Crown's plate.
- **Prove Your Worth** (on the game's existing request chain, the same one as Dee's, in `npcs.json`):
  - The gatekeeper, Varric Holm (`data/npcs.d/gates.json`), stops the player the first time they come up to the gates.
  - Asked what it would take, he sets three deeds:
    - Copper rank at the Adventurers' Guild (3 contracts);
    - beating Grafter Wyle, the keeper of floor 5;
    - a writ of standing from Farrowgate's Deputy Mayor.
  - The writ is Garrick's own request: eight sunwheat and eight potatoes for the town's stores. It is only offered once the gatekeeper has asked for it.
  - Turned in before all three are done, he refuses, listing what is done and what is not.
  - Done, he grants leave and 250 tallies. When the talk closes, the gates swing open through every frame, with the view drawn to them. They stay open after a reload, and nobody stops the player again.
  - The guards keep their posts and their patrol afterwards. The Journal lists it under Main and the requests under People.
- **Additions to existing systems:**
  - A chain step can now:
    - ask for several deeds by name (`need_flags`);
    - have its own question (`ask`);
    - wait for a flag before it is offered (`after`);
    - set a flag when taken on (`offer_flag`).
  - Dee's steps use none of these, and are unchanged.
  - Guild and Bounty ranks set a flag when reached (`rank_guild_copper` and so on). This is set again each morning, so older saves catch up.
  - NPCs and travellers can wear armour.
  - Street lamps can use another lamp's art.
- **Art:** `Tools/artgen/packs/forest.py`:
  - the marble road tiles;
  - forest trees and plants, deer, rabbits and birds, the cave and the chest;
  - the gates (4 frames, shut to open), the wall, towers, statues, banners, braziers, lamps and garden pieces.
- **Tests:** `Tests/GateTests.cs`, 5 tests.
  - Walking farm to forest and back.
  - The trail, the bridge, and the hidden places all reached on foot.
  - Drawing by day and night, the animals, forage and chests, saved.
  - The whole request: stopped, set, refused, the writ.
  - The gates opening, staying open after a reload, and the guards.
  - Result: 160 tests and 106 smoke checks pass through `Tools/corerun`. Pictures (shots f01 to f09) were taken and looked at.
- **Not yet:**
  - ~~The way through the open gates.~~ Done in Phase 6: walking into the open arch walks into the Grand Capital.
  - **No monsters in the forest.** It was kept calm; "clearing monsters from the forests" belongs with village development in Phase 7.
  - **No forest sounds of their own.** The farm's day and night music plays.
  - **Not tried in the Unity editor or a built copy** (the licence).

## Phase 6 record (30 November 2026)

Through the open Golden Gates is the Grand Capital (`World/Capital.cs`, 72x64 tiles). The world is now one walk end to end: farm, Farrow Road, Farrowgate, Northern Forest, Golden Gates, Grand Capital.

- **Shared code:** Farrowgate and the capital now share one base, `World/SettlementMap.cs`: buildings, residents, doors, places out of doors and paths. A registry (`Settlements`) says which settlement a building is in. Rooms, counters, notices and the townsfolk use it, so none of it is copied.
- **The capital:**
  - White marble streets with gold seams, and a canal crossed only on a grand bridge and two side bridges.
  - A plaza with a great fountain, statues and royal lamps.
  - The royal gardens: flower beds, topiaries, hedges and a fountain.
  - Banners, and marble walls with the Golden Gates standing open from the inside.
  - Royal guards in the Crown's plate at the palace doors and the gate, and one walking the grand avenue.
- **Districts and their trades** (each building has its own art, a room, and a keeper who is one of the capital's people, with a day of their own):
  - **Royal:**
    - **The palace:** shut until the keeper of floor 10 is beaten (the main story), then open while the court is awake. Its throne room holds Queen Aurelia and her steward. Her request, "The Crown's Commission", is to beat the Gatewright (floor 17); it pays 3000 tallies and makes the player Champion of the Realm.
    - **The Chancery:** the capital's notices, the palace's status and the royal merchant's days.
  - **Grand Crafting:**
    - **Master smith:** deep-floor blades, including two legendaries not sold elsewhere, and the forge for 40.
    - **Legendary gunsmith:** guns not sold elsewhere, and refits to tier 6 (Brannoch's stop at 4).
    - **Grand enchanter:** enchanting for 60, and reforging (once the farm's forge only) for its usual cost plus 120.
    - **Master jeweller:** two charms not sold elsewhere.
    - **Royal tailor and the Armoury Royal:** armour pieces from every keeper's set, opening as the player passes each keeper.
    - **Rare materials:** keepers' materials bought at 25% over and sold.
  - **Royal Commerce:**
    - **The emporium:** supplies by the crate.
    - **The Crown Bank:** one account with Farrowgate's. A royal account (1000) pays 3% a day up to 150, instead of 2% up to 40.
    - **The auction house:** stacks consigned in the day sell overnight for 90% to 160% of their value, less a 10% fee, and are collected in the morning. Four lots a day can be bid on, once each. It is offline: the bidders are the capital's traders, as the brief allows.
    - **Curios:** a new shelf every day.
    - **Ysolde of the Silk Road:** a stall in the plaza every fourth day, with things sold nowhere else.
  - **Royal Adventurers:**
    - **The Royal Guild:** deeper contracts at 1.8 times the pay, with its own ranks, Unsworn to Champion.
    - **The Elite Bounty Office:** keepers from floor 8 down and hall guardians, at double pay.
    - **The High Academy:** a lesson worth two and a half of Farrowgate's, once a day and separate from it. A chosen branch can be unlearned here, which was once the farm's alone.
    - **The Royal Arena:** a bell starts the day's challenge: so much damage to the dummies in ten seconds, scaled by level, for a purse and experience.
  - **Noble:**
    - **Larkspur Manor:** 6000. Once bought, a bed that sleeps to morning in the capital, and a strongroom that opens onto the farm's own storage.
    - **Valcourt House and Ashgrove House:** Lady Seraphine, Lord Edric and the Duchess Maren, with their own talk and relationships. Seraphine's request: fish from Farrowgate's pond. The Duchess's: rootglass and forest glowcaps.
- **The outer city stays useful:**
  - Its shops are unchanged and sell the basics.
  - The capital's stock is gated deep.
  - Farrowgate's lessons and boards run alongside the capital's.
  - The two banks are one account.
  - Its farm produce, fish and forage feed the capital's requests.
- **Data:** `data/services.d/capital.json`, `shop.d/capital.json`, `npcs.d/capital.json` and `interiors.d/capital.json`, merged by the existing fragment export.
- **Art:**
  - `Tools/artgen/packs/capital.py`: the capital's buildings in marble, blue and gold; the palace with its domes and wings; the great fountain, bridges, flower beds and the arena bell.
  - `packs/interiors.py` gains a marble floor, a royal wall, the throne, pillars, the auctioneer's podium and a grand bed.
- **Saved** (`TownState`): the royal account, the manor, each academy's lesson day, the arena, consignments, proceeds, the night's sales and the lots bought.
- **Tests:** `Tests/CapitalTests.cs`, 5 tests.
  - The gates both ways, every door and place reached on foot, and the bridges.
  - Every room and keeper, and every counter button pressed.
  - The palace and the requests.
  - The shops, reforge, respec, the royal account and the manor.
  - The auction, curios, the merchant, the arena, and the save.
  - Result: 165 tests and 106 smoke checks pass through `Tools/corerun`. Pictures (shots c01 to c12) were looked at.
- **Not yet:**
  - **Harder enemies around the capital, new class abilities, and special boss challenges.** The capital adds harder contracts, deeper stock and the Gatewright commission, but no new monsters or abilities.
  - **The auction house is single-player.** Its bidders are the capital's traders; there are no other players.
  - **Mounts** (planned since Phase 3). The capital has no stables.
  - **Not tried in the Unity editor or a built copy** (the licence).

## Phase 7 record (30 November 2026)

The economy behind every counter, the keepers as people the player gets to know, and Farrowgate growing with what the player puts into it.

- **Stock and restocking** (`Game/Economy.cs`):
  - Every keeper holds so many of each thing, worked out from its price: about a dozen of cheap things, a few of dear ones, and one at a time of the rarest. Data can set its own number (`stock`).
  - A quarter of a shelf comes back each morning; a lone rare thing every other morning. Sold out, the shelf says so.
  - The pedlar's, the royal merchant's and the curios stalls hold a few of each, for their day only.
  - Weapons are as before (gone from the shelf once owned). Dee's bench never runs out (`"stocked": false`), as before.
  - The shop list shows how many are left; the detail says when more comes in.
- **Supply and demand:**
  - What is sold in a settlement piles up there. Past what its market takes in a day (more of cheap things, fewer of dear ones), each more fetches less, down to half. The glut halves each night.
  - Farrowgate and the capital are separate markets, so selling in one does not lower prices in the other.
  - The shop says when the market has plenty, and what selling the whole stack comes to.
  - The farm's shipping bin pays the value as it always has, however much goes in.
- **The larder** (agricultural shortages):
  - Farrowgate's food settles each day toward what its own fields give that week. Most weeks are fair; now and then one is poor (a shortage) or good. The first week is always fair.
  - Produce sold in Farrowgate fills the larder. Short of food: food costs up to 30% more (the inn's meal, the bakery) and produce fetches up to 25% more. With plenty, the other way about.
  - The Market Hall's keeper and the notice board say how the larder stands and how the week's harvest is. The capital's prices do not follow it.
- **Keepers** (merchant relationships, on the existing trust system):
  - Every counter knows its keeper. Their trust takes up to 12% off their prices and adds up to 8% to what they pay.
  - Custom: every 120 tallies spent at a keeper's counter is a point of their trust, two a day at most.
  - Gifts: anyone can be given one thing a day from the pack ("Give a gift" in the talk). What they love is worth three trust, what they like two, anything else one. Every person in the game has their own loves and likes.
  - Kept back for friends (exclusive stock): some things are only offered at a keeper's trust (Bram's rare metal before the floors would sell it, Mother Sorrel's glowcaps, Nessa's ammunition by the crate, the jeweller's rootglass charm at level 8, Old Finn's eels), and some only after a request.
  - Requests (on the existing request chain): Bram teaches smelting rare metal at any forge; Mother Sorrel a double tonic; Nessa twice the shells from the same metal; Bryony the baker bread from sunwheat. Hob opens his bulk packs; Gwen draws the plans for the cottages; Ada and Old Finn pay well. Shown with a star in the shop list: kept back for you.
- **Village development** (`Game/Development.cs`, `data/services.d/development.json`):
  - The Town Hall's keeper has a new button, "Town projects". Each project wants money and materials, given a little at a time from the pack and the purse. A finished project sets a flag (`town_<id>`) and shows in the world.
  - Reputation comes from projects, from requests done for Farrowgate's people and from contracts at its boards: Newcomer, Familiar Face, Friend of Farrowgate, Respected, Pillar of Farrowgate. It opens later projects, and the town's shops carry more as it grows.
  - The projects and what each does:

| Project | Needs | What it does |
|---|---|---|
| Expand the Market | 300, wood, stone | Four new stalls south-west of the square (ground kept for them before, with a sign); the Market Hall sells seed by the bundle |
| Restore the Glasshouse | 250, wood, fiber, stone | The Glasshouse (shut before, with a sign) trades: Mae sells seed bundles, herbs and glowcaps, and buys produce |
| Widen the Community Fields | reputation 1; 200, seed, wood | The fields reach the track, planted, with a scarecrow and hay; the larder settles higher every week |
| Man the Walls | reputation 1; 400, stone, copper, scrap | Braziers at both gates and the town watch on the avenue; raids on the farm come three nights later each time |
| Clear the Northern Forest | reputation 1; 10 beasts and 100 | From dusk, hogs and rooks roam the forest until ten are slain; then a warden keeps the trail and two more forage spots grow by it |
| Bring in the Traders | reputation 2, after the market; 800, produce | The pedlar comes every two days instead of three, with two more things to sell; the traders' wagon waits inside the south gate |
| Build New Cottages | reputation 2, after Gwen's request; 1200, wood, stone, fiber | Two cottages and the Hearth Bakery on the building site by the south-east wall; four new people move in: Bryony the baker (her own counter), Cal and Juniper Reed, and Ned the lamplighter |
| Brighten Farrowgate | reputation 3, after the cottages; 600, stitchleaf, herbs, glowcaps | Flower beds along the avenues, banners at both gates, more planters round the fountain |

- **New content:** the bakery's bread, honey cake and hearth pie (food, healing); four recipes; the Glasshouse's and the bakery's shops; three buildings with rooms; four residents. Art in `Tools/artgen/packs/village.py` (the three buildings, timber and stone piles, crop rows, a scarecrow, Farrowgate's banner, three food icons).
- **Saved:** stock bought, gluts, the larder, projects, what was given, the beasts slain (`TownState`); each person's gift day and custom (`NpcState`). An older save loads with full shelves, a steady larder and no projects.
- **Changes to existing behaviour:**
  - Shops run out and restock, prices follow the market, the larder and the keeper's trust. Dee's bench and the shipping bin are unchanged.
  - The inn's meal follows the larder.
  - The forest is no longer always calm: beasts come at night while the town's project to clear them is open (from reputation 1).
  - Two existing tests changed: the town's building test expects the three new buildings to wait for their project, and the townsfolk test reads a trade from the data rather than through its flag.
- **Tests:** `Tests/EconomyTests.cs`, 6 tests (stock, demand, the larder, keepers, requests, and every project finished into the world and kept in the save). Result: 171 tests and 106 smoke checks pass through `Tools/corerun`. Pictures (shots e01 to e15) were looked at, and two layout faults they showed were fixed (the new stalls against the barn's roof, sparse crops).
- **Not yet:**
  - **Buying does not raise prices.** Demand works on what the player sells; buying a shelf bare only empties it until the restock.
  - **NPC-to-NPC trade** (keepers restocking from each other, or from the farm) is not simulated.
  - **The new residents have no requests of their own** apart from Bryony's.
  - **Not tried in the Unity editor or a built copy** (the licence).

## Phase 8 record (30 November 2026)

Saves for the whole world, its own music for each place, what it all costs to run, and a full test pass.

- **Resuming where the player was** (`Game/Game.cs`, `Game/State.cs`):
  - Every save writes down the map the player is on and where they stand: the farm, the road, Farrowgate, any room, the forest or the capital (`WorldState.place`, `px`, `py`). "Continue" builds that map and puts the player back on that spot, at the hour it was. People are where their day has them then (their positions come from their schedules, so nothing else needs saving).
  - A save taken on a floor of the Cuttings resumes at the farm, as before: the run itself is never saved.
  - Safe fallbacks: a room that is gone or not yet built, the capital without leave to enter, the palace while it is shut, or anything unknown resumes at the farm. A spot something now stands on resumes at that map's own way in. A save from before Phase 8 has no place and resumes at the farm.
  - Walking from one map to the next asks for a save, so quitting just after arriving resumes there. Crash recovery still brings the player home to the farm, on purpose.
  - Everything the expansion added was already saved (Phases 3 to 7: the bank, contracts, books, fish, forage, the capital's accounts, the auction, stock, gluts, the larder, projects, gifts, trust and requests); the test below checks it across a resume.
- **Music for each place** (environmental audio): four new pieces made by `Tools/music/compose.py` (as all the game's music is): `town_day` (a plucked market tune), `town_night` (warm keys, also the capital's night), `forest_day` (harp and flute with birdsong) and `capital_day` (brass, strings and timpani). The forest at night has the farm's crickets; the road keeps the farm's music. A room plays its settlement's. Fights still bring the fight music anywhere. They match the other tracks' loudness, with the same Unity import settings.
- **Optimisation and bounds:**
  - The path-finder's route memory is capped (512 routes per map), and auction lots bought more than 30 days ago are forgotten, so a long game cannot grow them without end. The stock book, gluts and stall purchases were already pruned (Phase 7).
  - Measured (`perf:` test, through `Tools/corerun`), at each place's busiest:

| Place | A tick | Building a frame | Building the map |
|---|---|---|---|
| Farrowgate at 18:00, everything built | 0.014 ms | 0.21 ms | 3.9 ms |
| The Grand Capital at 18:00 | 0.011 ms | 0.18 ms | 3.0 ms |
| The forest at night, beasts abroad | 0.014 ms | 0.19 ms | 1.4 ms |
| The road | 0.003 ms | 0.14 ms | 0.5 ms |
| The farm | 0.003 ms | 0.13 ms | 0.3 ms |
| The tavern of an evening | 0.004 ms | 0.07 ms | 0.1 ms |

  - After forty busy days the save is about 22 KB, written in well under a millisecond.
  - These are the core's own costs, without Unity's drawing of the frame, which this cannot measure.
- **Tests:** `Tests/WorldSaveTests.cs`, 6 tests: resuming in every kind of place, on the spot, and from a floor at the farm; the fallbacks and an old save; the day, shelves, projects, trust, requests and people after a resume; each place's music; the costs above, with budgets (a tick under 2 ms, a frame under 4 ms, a map under 150 ms, a save under 400 KB); and three laps of the whole world, by day and night, in and out of doors, saving all the way, then resuming where it ended.
  - One existing check changed: the town's "calm music plays" check now accepts the town's own calm music.
  - Result: 177 tests and 106 smoke checks pass.
- **Not yet:**
  - **Not tried in the Unity editor or a built copy**: the editor's licence still needs renewing in Unity Hub. All of the expansion has been tested through `Tools/corerun` and painted pictures only, so the next step is to open the project in Unity, let it import the new scripts and music, play it, and make a Windows build.
  - **No ambient sound effects** (crowd murmur, wind, water): each place has its own music, and the existing sound effects play as before.
  - **Multiplayer** is still only planned: nothing here assumes one player beyond what the game already did, and the auction's bidders are the capital's traders.

