# Farrowgate content guide: biomes, enemies, events, weapons, cosmetics

Everything here is data plus a little code; add content by adding data.

## Biomes (`Content/data/biomes.json`, `World/Biomes.cs`, `World/Floor.Biomes.cs`)

| Biome | Floors | Ground and features | Hazard |
|---|---|---|---|
| Windbreak | 1–4 | the original fields, farms, cave (unchanged layout) | fog |
| Orchard | 5–8 | grafted fruit-tree groves, a cider press, bogs with reeds | bogs slow you |
| Yards | 9–12 | cinder ground, slab roads, container lanes, a crane | oil slicks ignite when something explodes |
| Hollow | 13–16 | dark: only glowcaps, rootglass and your lamp light it; rock pillars, pools | webs hold you, vents breathe poison |
| Threshold | 17–19 | paved courts ringed with columns, a half-built arch | rune flagstones go off when stood on |
| Rootbed | 20 | woven loam, spire groves, eyes that open as you pass | root snares |

A biome entry names its tiles, its skin (`b_<biome>_*` art), its tall node
(`fruit_tree`, `post`, `bigcap`, `column`, `spire`), its ore, its litter and
undergrowth, and its roster (`melee`, `ranged`, `lurker`, `special`, each
`[id, weight, first floor]`) and mini-bosses. Art: `Tools/artgen/packs/biomes.py`.

## Enemies (`Content/data/enemies.d/mobs.json`, `World/Enemy.cs`, art `packs/mobs.py`)

Behaviours: rusher, shooter (with `burst`), ambusher, leaper, flyer, exploder,
healer, summoner (`summon`), shield (`shield` fraction from the front),
teleporter, stealth, sniper, turret (`fixed`), brute, caster.

Elites roll affixes (Hasted, Shielded, Vampiric, Volatile, Thorned, Regrowing;
husks stay Twinned) with an aura and a name plate. A champion (Elite
Challenge) has three.

Mini-bosses are enemies with `"mini": true`, a `title`, a `special`, a
`weapon` and a `cosmetic`, drawn from their own `<sheet>_mini` art. Floors get
one or two (`Floor.MiniBossCount`) in a lair; rewards are in
`Rewards.MiniBossDefeated`.

## Floor modifiers (`World/FloorMods.cs`)

Enemy Frenzy, Darkness, Toxic Ground, Blood Moon, Double Spawn, Regenerating
Enemies, Faster Enemies, Explosive Enemies, Low Gravity, Reduced Healing,
Elite Invasion, Treasure Hunt, Boss Rage. Rolled per floor from their own
random stream, shown on arrival and on the HUD. Most pay for themselves in
experience, tallies or luck.

## Events and treasure (`World/FloorEvents.cs`, `World/Floor.Extras.cs`)

Blood Altar, Greed Chest (a walled room, two waves), Elite Challenge, Time
Trial. Hidden vaults (a sealed room with one cracked wall) from floor 3, and
treasure crates that roll extra gear, ability rerolls, cosmetics and tonics.

## Weapons (`Content/data/weapons.d/arsenal.json`, `Combat/WeaponUniques.cs`, art `packs/arsenal.py`)

Classes: pistol, revolver, smg, rifle, shotgun, sniper, mg, energy,
experimental, bow, crossbow, melee. Named weapons (`"named": true`) have a
`unique` passive, a `lore` line, and sometimes a Weapon Art (`art`: storm,
sunburst, bloom, rend, eclipse, quake) that charges with damage dealt and goes
off on a clean reload (guns) or the third blow of a combo (melee). Every
keeper's weapon exists and can also be forged.

## The forge and materials (`Content/data/recipes.d/forge.json`, `buildables.d/forge.json`)

New materials: rare metal (yards, threshold), rootglass (hollow, threshold,
rootbed), glowcap, resin, chitin, sinew. Build a Forge at home (it needs
rootglass and rare metal) to forge every beaten keeper's weapon at rank B or A,
their set's chest piece, better tool heads and new weapons. Rare metal and
rootglass also feed the top melee upgrades; deep armor upgrades want sinew
and chitin.

## Cosmetics (`Tools/artgen/cosmetics.py`, `Loot/Cosmetics.cs`)

37 trophies: one per keeper, one per mini-boss, and capes and banners found
in treasure. Worn at the mirror ("Trophy"), each in its slot (hat, mask,
back), taking that slot over. Unlocks are permanent (`PlayerState.outfits`).

## Rebuilding the art on Windows

`python build_all.py` then `python packs.py --all` in `Tools/artgen`. The
merger no longer needs Linux file locks. Fonts render one pixel differently
on Windows, so keep `Assets/StreamingAssets/fg/art/ui/ui.png` and `ui.json`
from the original build.

## Superpowers (`Content/data/powers.json`, `Core/Powers/`, art `packs/powers.py`)
Class, element, ability, mastery, companion, quest and shrine data all live in `powers.json`.
The awakening odds are the `awakening.weights`. Companion sheets are named
`sum_<species>_<stage>` and ability icons `pw_<ability id>`.
`Docs/POWERS_PLAN.md` explains the rules.
Relics (`relics`) and secret dungeons (`dungeons`) live in the same file. A relic's `effect` must
be one of `Powers.RelicEffects` (see `Powers/Relics.cs`). Its icon is `relic_<id>`. Dungeon props
are named `sanctum_seal_<class>`, `sanctum_gate_<class>` and `sanctum_reliquary_<class>[_open]`.
After you change any data, run `export_unity.export_data()` (or `build_all.py`) so the game sees it.
