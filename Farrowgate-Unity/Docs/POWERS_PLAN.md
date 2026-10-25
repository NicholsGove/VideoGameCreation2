# Superpowers: classes, awakening and evolution (plan and design notes)

## Phase 1: what exists and what it means for this system

| Existing system | File | What the powers do with it |
|---|---|---|
| Abilities (50 picks, 3 active keys Z/X/C) | `Core/Progression/Abilities.cs` | Left alone. Class powers are a separate system on their own keys. |
| Ability cooldowns | `Abilities.cd[]` | **Reset on every map change.** Class powers keep their own saved cooldowns instead (see below). |
| Damage | `Core/Combat/Combat.cs` `Strike()` | Every power hit goes through it (crits, stats, statuses, kill credit). |
| Statuses | `Core/World/Statuses.cs` | Burn, Poison, Bleed, Shock for element effects. |
| Enemies | `Core/World/Enemy.cs` | Gain `Freeze()` and a taunt target (the Bear). Death stays the normal `Die()` path. |
| Bosses | `Core/World/Bosses/BossBase.cs` | Crowd control uses the existing break-meter `Stun()`, short, never during death. Bosses take power damage through `TakeDamage` like any hit. |
| Companions | `Core/World/Companions.cs` | The Wasp and Twin stay. Summons are a new entity with health, AI and a lifetime. |
| Input | `Unity/InputReader.cs`, `Player.cs` `Act` | New actions: Power (V / LT+A), Ultimate (G / LT+RB), Hybrid (Y / LT+D-pad right), Class (N / D-pad left). |
| Pause | `Game.StepTick` | Power cooldowns tick only while the world runs, like everything else. |
| Save | `Core/Game/PlayerState.cs` | A `powers` block; older saves load with no awakening and are offered one. |
| Data | `Content/data/*.json` | The project's data convention is JSON, not ScriptableObjects. Everything is in `powers.json`. |
| UI | `Core/Ui/*`, `Gui.cs` | Same panels, fonts, palette and paper boxes as the ability cards. |

## The odds in play (chosen 25 October 2026)

The game now uses the **ordered** mode (`powers.json` → `awakening.mode`):

| Awakening at level 5 | Chance |
|---|---|
| All Class | 0.001%, rolled first |
| Dual Class | 1% of the rest |
| Knight, Mage or Summoner | the remaining ~99%, split equally (about 33% each) |

**Reawakening** (`powers.json` → `reawakening`):
* **When:** an awakened player with one or two classes rolls again at every 5th level after the
  awakening (10, 15, 20, ...).
* **Odds:** All Class is tried first at 0.001%, then Dual Class at 1%. Dual only applies to a
  single class; a Dual Class can still reawaken into All.
* **Dual** adds one random missing class. **All** adds every missing class.
* **What is kept:** mastery, elements, relics, paths and the class in use. A new Knight or Mage
  is asked for its element. A trait inherited from a class the player now really has is freed.
* **Shown with** the awakening's reveal ("Reawakened: Dual Class", the new class tagged NEW) and
  the awakening sting.
* **Saved:** the roll is saved at once, with the last level rolled for (`reawaken_level`), so
  reloading never rolls a level twice. A save from before this starts counting at its current
  level.
* **Tests:** `Powers.forceReawaken` makes every reawakening roll one outcome.

## The earlier probability table (kept as mode "weights")

| Awakening | Weight in `powers.json` |
|---|---|
| Knight | 49.4995 |
| Mage | 49.4995 |
| Summoner | 1 |
| Dual Class | 0.001 |
| All Class | 0.0005 |

* The table totals **100.0005**, not 100. The game treats the numbers as weights, so
  the real chances are each weight divided by 100.0005: Knight 49.49925%, Summoner 0.999995%,
  and so on. The difference is half a millionth. Change the weights so they total 100 if exact
  percentages matter.
* It also conflicts with the design described alongside it: there, Dual Class was 1% and
  All Class 0.001%, and section 6 calls Dual Class 0.001% while section 7 calls All Class
  0.001%. The table is used as given. The weights live in one place, `powers.json` →
  `awakening.weights`, and are validated at load (none negative, total above zero).
* One weighted roll picks exactly one outcome. A Dual Class awakening then picks two
  different standard classes, each pair equally likely.
* The roll happens once, when the player first reaches the awakening level (5), and is saved
  at once. Loading never rolls again.

## Cooldown rules

| | Persists through | Resets on |
|---|---|---|
| Class power cooldowns | pause (frozen), floor changes, going home, death, save and load | nothing: they only run down |
| Summon duration | — | leaving the floor, dying, going home (the summon is gone, safely) |
| Summon cooldown | everything above | starts when the summon ends (configurable: `summons.cooldown_from_end`) |
| Class switching | — | never touches a cooldown: each ability keeps its own timer |

Switching class never dismisses a summon, and never lets a second one be called while one is out.
That is the configurable default, `summons.keep_on_switch`.

## Not in this pass (documented integration points)

* Online play: definitions (`PowerDefs.cs`), state (`PowerState.cs`), execution (`Powers.cs`),
  summon AI (`Summon.cs`), effects (`PowerFx.cs`) and UI (`PowerPanels.cs`, `Hud.cs`) are
  separate. On a host, `Powers.Use` is the call to validate, and damage already goes through `Combat`.

## Status (22 October 2026)

All phases are implemented: data model, awakening, Knight, Mage, Summoner, Dual and All Class,
mastery and evolution, shrines and quests, UI, save and load, and tests.

**Controls**

| Action | Keyboard | Controller |
|---|---|---|
| Class power | V | LT + A |
| Ultimate | G | LT + RB |
| Hybrid (Dual or All Class) | Y | LT + Right |
| Switch class, or open the class panel | N | D-pad left |

**Tests:** `Core/Tests/PowerTests.cs` has 9 tests. They cover:

* the awakening roll and its validation, and that it never rerolls on reload;
* every Knight and Mage element;
* the Spatial Slash against ordinary enemies, elites and keepers;
* the Mana Blast: kills, keeper cap and walls;
* companions: one at a time, expiry, cooldown from the end, going home;
* every companion form, evolution and the dragon;
* Dual and All Class switching with no cooldown bypass;
* save and load;
* a keeper killed with powers.

On 22 October all 59 unit tests and the 104 smoke checks passed. The Windows build was rebuilt.

Older tests run with `Rig.awakening = false` (the default), so their hero stays powerless and the
awakening reveal never pauses them. The power tests turn it on.

## Legendary class equipment and secret dungeons (added 22 October 2026)

**Relics.** Each class has its own relic slot, managed in the class panel's Relics tab. A relic
gives its stats while its class is in use, and changes how one of that class's powers works.
Relics never drop at random. Each class has two:

| Class | Relic | Effect |
|---|---|---|
| Knight | Oathkeeper's Pauldron | Every foe the Elemental Slash strikes mends 2% of your health |
| Knight | Brand of the Seventh Gate (mastery 4) | The slash cuts again half a second later, at 60% |
| Mage | Wellspring Circlet | Each kill by a bolt takes 6s off its cooldown |
| Mage | Stormglass Orb (mastery 4) | Bolts leap to one more nearby foe, at half strength |
| Summoner | Wildheart Mantle | The companion stays 50% longer; its kills mend 2% of your health |
| Summoner | Beastcaller's Horn (mastery 4) | Your power while a companion is out rallies it: healed and enraged for 8s, once per call, with no cooldown spent and never a second companion |

**Secret dungeons.**
* **The dungeons:** the Oathvault (Knight), the Drowned Archive (Mage) and the Wildheart Den
  (Summoner).
* **When one appears:**
  * on floors 5 to 19;
  * only for a player who has that class and still has a relic to win there;
  * at most one per floor, with a 35% chance each;
  * after `dungeon_pity` (3) floors in a row without one, the next floor in range is certain to have one.
* **The building:** a walled room of 15 by 11 tiles. Its door looks like plain wall until the
  player comes within about 7 tiles, or a Crow companion spots it. Then it glows and is marked on the map.
* **A run:**
  1. Only the matching class can break the seal; any other class is told to switch.
  2. Stepping inside closes the door and starts 2 waves.
  3. The inner gate then opens on a champion guardian.
  4. When the guardian falls, the reliquary opens and the door unseals.
  5. The reliquary gives the next relic in order, plus gear, money and experience.
* **Code:** `World/Sanctum.cs` (the dungeon), `Powers/Relics.cs` (relics, the dungeon roll and the
  effects). Data is in `powers.json` → `relics`, `dungeons` and `dungeon_pity`.
* **Saving:** owned relics, the slot for each class, clears and the pity counter are saved in
  `PowerState`. The dungeon itself belongs to its floor, like everything else there.

**Tests:** `Core/Tests/RelicTests.cs` has 5 tests:
* the data and art;
* the slots, stats and saving;
* where dungeons appear, the pity rule, and room found on at least 90% of floors with the door always reachable;
* a whole dungeon from the hidden door to the relic;
* every relic effect.

On 22 October all 64 unit tests and the 104 smoke checks passed, and the Windows build was rebuilt.
