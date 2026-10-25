# Master implementation plan (Phase 0, 23 October 2026)

This plan answers the "Master Implementation Prompt". It is based on an inspection of the
project as it is, not on assumptions about a typical Unity project.

## How the project is built (what must be preserved)

* **Unity is a thin host.**
  * `Assets/Farrowgate/Unity/` holds the host: `GameRunner`, `FrameRenderer`, `InputReader`,
    `UnityHost`, `SfxPlayer`.
  * Everything else is plain C# in `Assets/Farrowgate/Core`: a deterministic simulation with
    no per-entity GameObjects, prefabs or per-floor scenes.
  * Entities are C# objects in `MapBase.entities`. Shots, sparks and floating text are value
    structs in capped lists.
* **Content is data, not ScriptableObjects.**
  * Content lives in JSON under `Content/data` (with `*.d/` fragment folders). The game reads it
    from `StreamingAssets/fg/data` after `Tools/artgen/export_unity.export_data()`.
  * The prompt allows "ScriptableObjects or another suitable data-driven approach". JSON is the
    existing approach and stays; a second data system would conflict with it.
* **Art is generated.** Pixel art is produced by Python (`Tools/artgen`, packs in `packs/*.py`)
  and merged into atlases. New sprites are written as pack code, never as placeholders.
* **The centres every system routes through:**

  | Responsibility | Central point |
  |---|---|
  | Damage | `Combat.Strike` |
  | Enemy deaths | `Enemy.Die`, then `Combat.OnFoeKilled` (deferred) |
  | Boss deaths | `BossBase.Die`, then `Floor.OnBossDefeated` (deferred, idempotent, each step in `g.Guard`) |
  | Class powers | `Powers.Use`, with cooldowns in `PowerState` |
  | Saving | `SaveFile` (versioned envelope with CRC32), atomic write in `UnityHost`, 3 rotating backups |
  | World changes during a hit | `MapBase.Defer` |

* **Multiplayer preparation already in place.**
  * Persistent state is split into `PlayerState` (per player) and `WorldState` (shared).
  * Input is a plain `InputState` snapshot.
  * Damage is decided only in `Combat`.
  * Netcode for GameObjects 2.13.3 and Multiplayer Services 2.3.3 are already in the package list.

## Existing systems to reuse

| Requested | Already in the project |
|---|---|
| Classes, awakening, Knight, Mage, Summoner, Dual and All Class, Mana Blast, Space | `Core/Powers/*`, `powers.json` |
| Summons, evolution, the Dragon | `Summon.cs`, `powers.json` → `summons`, the `ember_egg` quest |
| Mastery, shrines, trials | `Powers.GiveMastery`, the `shrines` and `quests` data, `FloorEvents` |
| Legendary class equipment, secret doors and dungeons | `Relics.cs`, `Sanctum.cs` |
| Combos, heavy attacks, stamina, dodge roll, weapon arts | `Player.cs` (three-hit combo, heavy third hit, roll with stamina) |
| Weapon traits | `WeaponUniques.cs` (about 35 named weapons with uniques) |
| Armour set bonuses | `sets.json`, `SetBonus` in `Data.cs`, `Stats.cs` |
| Blacksmith | the forge (`forge.json`), workbench, `Gear.UpgradeCost` |
| NPC relationships | Dee's trust thresholds, discount by trust, one quest |
| Status effects | `Statuses.cs` (burn, poison, bleed, shock, and others) |
| Boss weak points and armour | `BossBase.DamageMult` |
| Trophies, cosmetic rarity | `Cosmetics.cs`, trophy cosmetics |
| Floor modifiers, events, vaults | `FloorMods.cs`, `FloorEvents.cs`, `Floor.Extras.cs` |
| Damage numbers | `Bullets.Text` (capped at 120) |
| Difficulty scaling | `Difficulty.ForFloor` (per floor and per 10 levels) |

## Bugs and risks found

1. **The boss-death crash.**
   * The documented root cause was world changes made inside `TakeDamage` (`Docs/BOSS_GUIDE.md`,
     rule 1).
   * The fix is still in place:
     * `Die` runs once.
     * Removals are deferred.
     * `OnBossDefeated` returns at once if the arena is already done.
     * Each reward step is guarded.
   * No exceptions in the player's own logs (`Player.log` and `Player-prev.log`, 23 October), and
     no crash dumps.
   * New risk: powers, relics and dungeons add new damage sources, so Milestone 1 adds a test that
     piles killing blows from several sources on a boss in one step.
2. **The Controls screen does not list the power keys.** V, G, Y and N, with their controller
   chords, are missing from the in-game help text.
3. **The awakening probabilities conflict.**
   * The earlier prompt set Summoner 1%, Dual 0.001%, All 0.0005%; that is what the game ships.
   * This prompt says Dual about 1%, All about 0.001%, rolled rarest first.
   * The prompt also says to preserve an existing defined interpretation. So the shipped values
     stay, and an ordered "rarest first" mode and a forced test outcome are added as configuration.
     The values need the user's decision (see the end of this file).
4. **Hits carry no element.** `HitInfo` has no damage type, so the enemy weaknesses in 5.4 need
   one. It must be added in `Combat.Strike`'s order without changing existing numbers.
5. **There is no settings screen.** Volume, screen shake, flashing, damage numbers and rebinding
   (Phase 7) need a persistent settings file of their own, not the game save.
6. **Floor layouts shift for awakened players.** Generating a dungeon changes a floor's layout for
   that player. Floors are not saved, so saves are not at risk.

## New systems required, by milestone

Each milestone ends with a full compile, a run of `Batch.Smoke` (the smoke checks plus every unit
test) and a fixed bug list before the next one starts. Results are reported only as actually run.

| Milestone | Work | Depends on |
|---|---|---|
| 1. Project health | Multi-source boss-kill test; Controls text; baseline test run | none |
| 2. Core classes | Ordered rarest-first roll mode and a forced test outcome (configurable) | 1 |
| 3. Combat depth | Elemental damage types on hits; perfect-dodge counter; charged heavy attack; summon commands (attack, follow, guard, return, special); data-driven branching evolution; elemental fusion; awakened forms | 2 |
| 4. Rare progression | Hidden classes (data-driven, at least one fully built); power corruption; ability inheritance | 3 (branches, forms) |
| 5. Dungeon | Temporary run relics; Endless Challenge after floor 20 | 1 |
| 6. Equipment | Enemy elemental weaknesses (data); cursed gear; saved build presets | 3 (elements) |
| 7. Farm | Training dummies (no xp or loot); summoning sanctuary view; Bestiary research; trophy hall from real data; farm defence events | 5 and 6 |
| 8. Polish | Bestiary; quest journal; settings (volume, shake, flashing, damage numbers, rebinding) | 7 |
| 9. Stability | Save-version migration test; corrupt and partial save recovery test; performance soak; multiplayer-readiness notes | all |

## Files likely to change

* **Core:** `Combat.cs`, `Enemy.cs`, `BossBase.cs`, `Player.cs`, `Powers*.cs`, `PowerState.cs`,
  `PlayerState.cs`, `RunState.cs`, `Floor*.cs`, `Home.cs`, `Game.cs`, `Data.cs`.
* **UI:** `Hud.cs`, `PowerPanels.cs`, `Panels.cs`.
* **Tests:** `Tests/*`.
* **Data:** `powers.json`, `enemies*.json`, `items.d/*`.
* **Art:** `Tools/artgen/packs/*.py`.
* **Host:** `Unity/InputReader.cs`, only for the new bindings and settings.

## Performance, saves and multiplayer

* **Performance.**
  * Effects are already capped.
  * New per-frame code must not allocate in hot loops, and must not search the whole entity list
    every frame (use `PowerArt.FoesNear` or cached lists).
  * Endless scaling uses capped curves.
* **Saves.**
  * Every new persistent field is optional on load, with safe defaults.
  * Temporary run data stays in `RunState`, which is dropped on returning home.
  * The save version is raised only if a real migration is needed.
* **Multiplayer.**
  * Rules stay in `Combat`, `Powers`, `Enemy` and `Floor`. UI only reads state.
  * Every random outcome uses `g.Rnd` or a seeded `Rng`, so a host can replay it.
  * What would need server authority (to document in Milestone 9): `Combat.Strike`,
    `Powers.Use`, drops and rewards (`Drops`, `Rewards`, `Sanctum.UseReliquary`), and floor
    generation (seeded, so a host can send just the seed).

## Decision needed from the user

**Decided 25 October 2026: the ordered values, plus reawakenings (see `POWERS_PLAN.md`).**

The awakening odds:
* keep the shipped values (Summoner 1%, Dual 0.001%, All 0.0005%), or
* switch to this prompt's values (Dual about 1%, All about 0.001%, rolled rarest first).

Both are supported by configuration once Milestone 2 is done. Until the user decides, the shipped
values stay.

---

# Results (23 October 2026)

All nine milestones were worked through in order. Each one ended with a full compile and a run of
`Batch.Smoke`, the 104 smoke checks plus every unit test. On the last run, all **103 unit tests**
and all **104 smoke checks** passed, and the Windows build succeeded
(`Builds/Windows/Farrowgate.exe`, 101 MB, 0 errors).

## What each milestone added

| Milestone | Added |
|---|---|
| 1. Health | <ul><li>The boss-death path was confirmed fixed.</li><li>A test lands killing blows from every source on a keeper in the same moment, on floors 1, 5, 10, 15 and 20, and checks it dies once, rewards once and opens one exit.</li><li>The Controls screen now lists every key.</li></ul> |
| 2. Classes | <ul><li>An "ordered" awakening mode: rarest first, valid odds, configurable.</li><li>A forced outcome for tests.</li><li>Both modes are validated.</li></ul> |
| 3. Combat depth | <ul><li>Elemental weaknesses and resistances (`data/elements.json`): family defaults, per-enemy overrides, and a table for each phase of each keeper. A keeper's multiplier never goes below 0.25, so no keeper is ever immune.</li><li>The perfect-dodge counter.</li><li>The charged strike, which breaks a shield-bearer's guard.</li><li>Companion orders: follow, attack, guard, return.</li><li>Branching power evolutions with a respec.</li><li>Five elemental fusions.</li><li>Three awakened forms.</li><li>Mastery passives, including the Mage's spell barrier.</li></ul> |
| 4. Rare progression | <ul><li>Hidden classes as paths of a base class: Paladin, Chronomancer and Reaper (with wraiths), each opened by a hidden trial that only a real deed completes.</li><li>Five corruptions, each shown in full before it is taken and cleansable.</li><li>Ability inheritance: one trait, never by All Class.</li></ul> |
| 5. Dungeon | <ul><li>Boons, the temporary run relics: 11 of them, offered after keepers, mini-bosses and banners.</li><li>A hidden boon reliquary that can appear in a vault.</li><li>The Endless Challenge after floor 20: rotating floors, capped difficulty curves and its own record.</li></ul> |
| 6. Equipment | <ul><li>Cursed gear: shown in full before it is worn, and cleansable.</li><li>Three weapon traits that change how a weapon plays.</li><li>A set-bonus preview before equipping.</li><li>Saved builds: missing items are named and skipped.</li><li>Cosmetic rarity.</li></ul> |
| 7. Farm | <ul><li>Dee's five-step request chain, which gives blueprints.</li><li>A training dummy.</li><li>An enchanting table.</li><li>A research desk (the Bestiary).</li><li>A summoning sanctuary.</li><li>A trophy case.</li><li>Farm raids at night.</li><li>Reforging at the forge.</li></ul> |
| 8. Polish | <ul><li>Settings in their own file: volume, effects and menu volume, screen shake, reduced flashing, damage-number density, sprint toggle, status letters, and keyboard rebinding. Prompts and the Controls screen follow the bindings.</li><li>A quest journal with 7 sections.</li><li>Element-coloured damage numbers.</li></ul> |
| 9. Stability | <ul><li>An old-format save (like the player's own version 4 save) loads with defaults.</li><li>A load followed by a save writes exactly the same, twice over.</li><li>Nonsense in a save is cleaned up.</li><li>A 90-second soak averaged **1.15 ms a tick** with every effect at once, all caps held.</li></ul> |

## Bugs found and fixed while doing it

* **Money as an item.** Respec, cleansing and the Endless rewards treated `"tallies"` as an item,
  so they could never use the player's real money. `PlayerState` now treats `"tallies"` as the money
  field everywhere, and a stray money stack in a save is folded back in.
* **Text colour crash.** Every power's effect text looked its colour up with a null element, which
  would have crashed. The lookup is now null-safe.
* **The Return order never finished.** The companion's Return order could never complete: its
  follow spot is about 27 px from the player, outside the 24 px "arrived" radius.
* **The boon offer could not be escaped.** Closing a boon offer with Esc reopened it at once. Leaving
  it by any means now uses it up.
* **Secret dungeon placement.** Dungeons almost never found room (1 floor in 56). Fixed-position farms
  and caves could also overlap one and wall off its door.

## Architecture in one paragraph

Gameplay stays plain C#, data stays JSON, and art stays generated pixel art, as it was:
* **New rules** sit beside the systems they extend: partial classes of `Powers`, `Player` and `Floor`,
  plus small new modules (`Elements`, `Boons`, `Enchants`, `Bestiary`, `FarmRaid`, `Settings`).
* **Damage and deaths** still run only through `Combat.Strike`, `Enemy.Die` and `BossBase.Die`.
* **Temporary run state** (boons, the run) lives only in `RunState`. Permanent state lives in
  `PlayerState`, `PowerState` and `WorldState`, and every new saved field is optional.

## Setup in the Unity Editor

None. No ScriptableObjects, prefabs, scenes or input actions were added.
* **After changing any data,** run `export_unity.export_data()` (or `python build_all.py`) in
  `Tools/artgen`.
* **After changing art,** run `python packs.py <pack>`.
* **New art packs:** `farmstead.py`, plus additions to `powers.py`.

## Controls

| Action | Keyboard (rebindable) | Controller |
|---|---|---|
| Class power, ultimate, hybrid | V, G, Y | LT+A, LT+RB, LT+Right |
| Switch class or class panel | N | D-pad left |
| Companion order | J | LT+Down |
| Fusion | U | LT+Up |
| Awakened form | O | LT+Left |
| Charged strike | hold melee | hold RB |
| Perfect dodge | roll through an attack | roll through an attack |

The pause menu now also has Saved builds, Journal, Bestiary and Settings.

**Changed:** on a controller, D-pad up and D-pad down (heal and anchor) only act without LT held,
because LT plus the D-pad is now fusion and companion orders.

## Save notes

The save format stays at version 4.
* **New fields:** every field added this round is optional and safe at its default.
* **Unknown ids are dropped:** relics, branches, curses, enchantments, paths, classes and species.
* **Numbers are clamped:** mastery, cooldowns, meters and active class.
* **Old saves:** a save from before this work loads unchanged, and is offered the awakening at its level.
* **Settings** are a separate `settings.json` next to the save, never inside it.

## What would need server authority for online play

* `Combat.Strike`.
* `Powers.Use` and `CastFusion`.
* `Drops`, `Rewards`, `Sanctum.UseReliquary`, `Boons.Take` and `Enchants.Lay`.
* Quest completion (`CompleteQuest`, `TryEventQuest`, `StepTurnIn`).
* `FarmRaid` and floor generation. Floors are seeded, so a host can send just the seed.

UI reads state only. Every random outcome uses `g.Rnd` or a seeded `Rng`.

## Not done, or limited

* **Awakening odds:** still the user's decision (see above). The shipped values are active.
* **Legacy input:** the fallback input path (old Input Manager) was edited but is not compiled in
  this project's settings, which use the new Input System. It is untested.
* **Rebinding:** keyboard only. Controller buttons are fixed. UI and text size cannot be scaled
  beyond the window's whole-number pixel scale.
* **Hidden classes:** Paladin, Chronomancer and Reaper. Shadow Assassin was not made.
* **Secret rooms:** vaults, class dungeons, boon reliquaries and shrines exist. Merchant rooms and
  puzzle chambers do not.
* **Combat techniques:**
  * No separate parry. The perfect-dodge counter and the guard-breaking charged strike cover it.
  * No Mage teleport, apart from Rift Strike, which is a fusion.
  * No spell-cast interruption.
* **Awakened forms:** shown with glow, particles and the HUD, not with new character animation.
* **Companions** cannot be called at the farm, so companion orders cannot be tried on the training
  dummy.
* **NPCs:** only Dee exists, so relationships are hers.
* **Raids** fight the player only. They never target buildings, by design, so progress can never be
  lost.
* **Endless records** are local. There is no leaderboard service.
* **Audio:** no new music or per-biome audio.
* **Not playtested:** nothing here has been played by hand, so balance is unknown.

## Controllers (added 23 October 2026)

Supported pads:
* **Xbox:** every Xbox pad (360, One, Series), through XInput.
* **PlayStation 4:** the DualShock 4.
* **PlayStation 5:** the DualSense.

They all work over USB or Bluetooth on Windows, through Unity's Input System. Nothing restricts
the supported devices, and the most recently used pad is the one read. What was done:
* **Button names.** The pad in use is detected (`InputState.padKind`: xbox, ps4 or ps5). Every
  prompt and the Controls screen use that pad's names: Cross, Circle, Square, Triangle, L1/R1/L2/R2
  and Options on PlayStation (`Game.PadWords`).
* **Touchpad.** The PlayStation touchpad opens the pack, as do Share, Create and View.
* **On-screen keyboard.** With a pad, accept on a text field (the character's name, a build's
  name) opens a letter grid. B or Done closes it, before B ever closes the menu.
* **Lists.** Menus hand the focus on past a list's first or last row, so every button can be
  reached with the D-pad or stick.
* **Vibration.** Rumble when hurt, on a perfect dodge, on a charged blow and when a keeper falls.
  It has a setting (on by default), never runs while paused or in a menu, and stops when the
  window loses focus or the game quits.
* **Tests.** `ControllerTests.cs`: button names per pad, typing with the keyboard grid, list
  navigation, vibration rules.

**Not verifiable here:** a physical pad was not connected while building this. Plug in each kind
once and check the prompts and the rumble. If the game is started through Steam with Steam Input
on, Steam turns PlayStation pads into a virtual Xbox pad, and the prompts then say Xbox.
Controller buttons cannot be rebound in the game (Steam Input can do it).

## Next

1. Decide the awakening odds.
2. Playtest:
   * floors 1 to 10 with each class;
   * a secret dungeon;
   * a farm raid;
   * the Endless;
   * the settings screen with a controller and with rebound keys.
3. Balance, from what that shows: power damage and cooldowns, boon strength, raid size.
