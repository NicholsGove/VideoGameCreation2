# Writing a boss

A boss is three things, each in its own file so bosses never collide:

| what | where |
| --- | --- |
| the fight | `Assets/Farrowgate/Core/World/Bosses/<Name>Boss.cs` (a class deriving from `BossBase`) |
| numbers and words | `Content/data/bosses.d/<id>.json` (merged into `bosses.json` on export) |
| the art | `Tools/artgen/packs/<id>.py` (a pack: the boss sheet `<id>`, plus props for everything it brings) |

Optional: minions as ordinary enemies in `Content/data/enemies.d/<id>.json` with their
sheet in the same pack (`pack.enemy(...)`). An enemy entry looks like the ones in
`Content/data/enemies.json`; `behaviour` is one of `rusher`, `shooter`, `ambusher`, and
`draw` is the sheet name.

`Bosses.Create` in `Registry.cs` already maps every id to its class. Do not edit
`Registry.cs`, `BossBase.cs`, `Floor.cs` or any other shared file: if the framework is
missing something you need, write it inside your own boss file (helper classes are
fine there) and say so in your report.

The game core is plain C# 9 with no Unity types (namespace `Farrowgate`, folder
`Assets/Farrowgate/Core`). Positions are in art pixels, y grows downward, 16 px per
tile, 60 ticks a second. Read these before writing: `World/Bosses/BossBase.cs` (the
kit), `World/Bosses/HarrowBoss.cs` (a complete boss), `World/Zones.cs` (ground zones
and `SpriteAnim`), `World/Obstacle.cs`, `World/MapBase.cs` (the `Bullets` class at the
bottom), `World/Enemy.cs`, `Base/Math.cs`.

## What a fight needs

* **An identity.** One idea the player learns and then uses: a rule of the arena, a
  thing to bait, a rhythm, a weak point. Not "it shoots more".
* **Two or three phases** (`phases` in the data are the health fractions where the
  next begins). Each phase adds or changes something visible; the last should feel
  like the boss is desperate, not just faster. `OnPhase(p)` is called once per phase:
  announce it (`g.Toast`, `Say`, a roar, a change of sprite or colour).
* **Fair warning.** Everything that hurts is announced by a wind-up animation, a
  marked zone, a line on the ground, a sound, or all of them, for at least 0.5 s
  (0.35 s for small quick hits). The player dodges with a roll (0.3 s of
  invulnerability, about 75 px) and walks at 82 px/s, sprints at 119. If an attack
  cannot be avoided by a player who saw the warning, it is a bug.
* **Breathing room.** After a big attack leave a second or two where the boss can
  be hit. A boss that is always attacking and never open is exhausting, not hard.
* **A reward for understanding.** The break meter (fills from hits, staggers the boss
  when full) is automatic. Add your own opening on top: `Stun(seconds, "TEXT")` when
  the player does the clever thing. Hits on a stunned boss do double damage.
* **Bounded.** Cap everything you spawn: adds (`Adds() < n`), obstacles, pools.
  Nothing may accumulate over a long fight.

## The kit (`BossBase`)

State you get: `def` (the data), `hp`, `maxHp`, `phase` (1..), `state` (a string for
your own state machine), `stateT`, `clock` (seconds in the fight), `facing`, `stunT`,
`spr` (your sheet, or null), `accent` (the boss colour from data), `pos` (ground
point), `map`, `floor`, `g` (the game: `g.Rnd`, `g.Sfx(name, pitch, db)`,
`g.Toast(text)`).

Override:

    protected override void OnStart()                 once, when the floor is built
    public override void BuildArena()                 furnish the field (also at build time)
    public override void Activate()                   the fight begins (call base)
    protected override void Tick(float dt)            every tick, stunned or not (call base: it steps spr)
    protected override void Fight(float dt, Player pl) every tick while not stunned: your state machine
    protected override void OnPhase(int p)
    protected override float DamageMult(HitInfo info) weak points and armour; 0 = "no effect"
    protected override void OnStunned() / OnStunEnd()
    protected override void OnDying()                 death throes begin (1.5 s; zones, shots and adds are already cleared)
    public override void OnDefeated()                 leave remains (default: the prop "<id>_remains" if it exists)
    public override void Draw(Frame f)                default: shadow + sprite + stun stars

Space: `ArenaBox` (RectF, world units, inside the fence; about 600 x 380),
`ArenaCenter`, `ArenaPoint(margin)`, `ArenaPointAwayFrom(p, minDist)`,
`ClampToArena(p)`, `ToPlayer(pl)`, `DistTo(pl)`, `BodyCenter()`.

Movement: `Slide(motion)` (walk with collision, returns what it bumped),
`MoveToward(target, speed, dt)` (true on arrival), `Face(dir)`, `Teleport(p)`,
`SetPresent(false)` (not solid, not hittable: burrowed, in the air, between places),
`Go(state, seconds)`.

Hurting the player:

    Blast(at, radius, warn, damage)                    marked circle, goes off after `warn` seconds
    Lane(a, b, width, warn, damage)                    marked lane, swept after `warn`
    Wave(at, startRadius, speed, seconds, damage, gapAngle:, gapWidth:)   ring rolling outward, with an opening
    Pool(at, radius, seconds, dps, slow:, warn:)       stays on the ground
    Shoot(from, dir, speed, damage, range, color)      one round pellet
    ShootEx(new Bullets.Shot { pos, vel, dmg, left (range), color, radius, turn, accel, homing, wave })
    Fan(dir, n, spreadDeg, speed, damage, range, color), Radial(n, speed, damage, range, color, offset)
    Touch(pl, radius, damage, pushDir)                 contact damage while the body itself is the weapon
    pl.drift += velocity;                              push or pull the player this tick (wind, suction): set it every tick
    pl.TakeDamage(Dmg(x), new HitInfo { hasDir = true, dir = d })   a direct hit you resolved yourself

All of the helpers scale damage for the floor (`Dmg`) and shorten warnings a little on
deep floors (`Wait`). Write damage numbers as if for floor 1: a light hit is 8 to 12,
a normal hit 16 to 24, the big telegraphed one 30 to 40; the player has about 100 to
130 health there. Every zone helper returns the `Zone`, so you can set more on it:
`z.onFire = _ => ...` (do something when it goes off: spawn, shake, sound),
`z.follow = entity`, `z.sprite = "prop_name"` (drawn while live), `z.knock`, `z.color`.
Zones and shots made through the kit are removed when the boss dies.

Company: `Summon(enemyId, at)` (an ordinary enemy, removed with the boss),
`Spawn(entity, at)` (anything of your own; it gets the group `boss_add` and is removed
with the boss), `Adds()` (how many of both are alive). `BossPart` is a hittable piece
that passes damage to the boss (`mult`, `onHit`): heads, segments, twins, weak points.
`Obstacle` is a prop with a footprint that can be solid, breakable, usable: pillars,
bells, levers, cocoons. Break and use callbacks run after the step, so they may change
the world freely.

Feedback: `Say(text)` (floating text over the boss), `Shake(amount)`,
`map.bullets.SparkAt(pos, color, count)`, `map.bullets.Text(pos, text, color)`,
`map.AddFx(...)`. Sounds that exist: `roar hit kill break shot shotgun spit swing gate
coin pickup levelup hurt roll reload clean jam empty chop harvest build ui`; vary them
with pitch (`g.Sfx("roar", 1.4f, -6f)`).

Drawing: `f.world` is a `RenderList`. In `Draw` the list is already set to the sorted
layer at this entity's y. `DrawShadow(f, halfWidth)`, `DrawSprite(f)`, `DrawStun(f)`
are the pieces of the default. `spr.Play("name")`, `spr.Play("name", true)` to
restart, `spr.done` (a one-shot finished), `spr.flip`, `spr.Has("name")`. Other
things: `r.Prop(name, x, y, frame, flip)`, `r.Rect`, `r.Line(a, b, width, color)`,
`r.Disc(cx, cy, rx, ry, color)`, `f.Light(pos, color, radius, energy)`. To draw on the
ground under everything set `r.layer = Layers.Decal; r.key = 0;` and restore
`r.layer = Layers.Sorted; r.key = pos.y;` afterwards; `Layers.Fx` draws over the scene.

More hooks, added after the first bosses were built:

    protected override float StunMult => 2f;          what a hit is multiplied by while stunned
    protected override string BrokenText => "...";    the words when the break meter fills (default: "BROKEN: it is wide open!")
    public override Vec2 CameraLean(Player pl)        how far the view leans toward the boss (default: a little, capped at 40 px)
    protected override void DyingTick(float dt)       every tick of the death throes
    map.weather = new Rgba(...)                       tints the whole scene; set it every frame while you want it (storm, eclipse)

The player now has abilities and statuses. Bosses and `BossPart`s take bleed, burn,
poison and shock like any enemy; you do not need to do anything for that. If you write
a minion as your own `Entity` instead of an ordinary enemy, count its death with
`g.EnemiesKilled++; if (g.Run != null) g.Run.kills++;` inside a `map.Defer`.
Things the framework now does for you, so do not write them again:

* The player cannot be squeezed out of the arena during a fight (`Floor.KeepInArena`
  runs after everything has moved). You do not need your own fence guard.
* The break meter does not fill while the boss is stunned, so a stun of your own
  cannot chain straight into BROKEN.
* `dotnet run --project Tools/SimHost --no-build -- bossseeds <id> 10 14` fights the
  boss over ten seeds and prints the mean and worst damage per second for each phase.
  One seed is noisy: judge balance by this, and it must report `0 failed, 0 not
  finished by the bot`. `-- boss <id> <dir or -> <seconds> <seed>` replays one seed.

Finished bosses to read for ideas, besides Old Harrow: `WeathervaneBoss.cs` (a boss
that never moves; wind that pushes the player), `TallymanBoss.cs` (decoys, its own
flying crows), `BroodSowBoss.cs` (burrowing, minions that heal her, helper entities),
`GrafterBoss.cs` (trees to fell, a boss that perches), `LeechBoss.cs` (ponds, a grab,
a mouth weak point), `BellringerBoss.cs` (rings with gaps on a dial), `WickerwifeBoss.cs`
(fire that spreads, a cage), `GantryBoss.cs` (a crane on a rail, crates as cover).
Do not copy their mechanics.

## Rules that keep the game from breaking

1. **Never change the world from inside `TakeDamage` or a hit callback** (`onHit`).
   Removing entities, clearing shots or zones, spawning the next thing: wrap it in
   `map.Defer(() => { ... })`, which runs after the step. Setting your own fields is
   fine. This is the rule the boss-death crash came from.
2. Do not keep references to things that may be removed without checking `.removed`.
3. Do not loop forever looking for a free spot: bound every search.
4. No `System.Random`, no time of day: use `g.Rnd` so a fight can be replayed.
5. Dying is automatic (`BossBase.Die` when health reaches 0). A boss made of several
   bodies decides for itself and calls `Die()`.
6. Everything must be drawable from the first tick: `Draw` is called every frame,
   including before `Activate` (the boss waits in its field, `active == false`).
7. No em dashes in any text the player reads. Plain, specific sentences.

## Working method

Work in your own copy of the project so that builds never collide:

    cp -r /home/claude/fgu /home/claude/w/<id> && cd /home/claude/w/<id>

1. Read the guide files and the code named above. Read your boss's entry in
   `Docs/BOSSES.md`: it is the design. You may improve on it, but keep the identity,
   the name and the rewards.
2. Art first, roughly: `Tools/artgen/packs/<id>.py`, then
   `cd Tools/artgen && python3 packs.py <id>` and look at
   `build/packs/<id>/preview.*.png`. See `Docs/ART_GUIDE.md`.
3. The fight: replace the stub in `World/Bosses/<Name>Boss.cs`.
4. Build and fight it with the test bot:

       dotnet build Tools/SimHost 2>&1 | grep -E " error |rror\(s\)"
       dotnet run --project Tools/SimHost --no-build -- boss <id> /home/claude/w/<id>/shots 14

   That fights every phase for 14 seconds each, saves a screenshot every 2.5 s into
   the folder and prints one line of numbers. **Look at the screenshots.** The bot
   circles, shoots, and steps out of marked ground; it is not clever. It should take
   roughly 1 to 6 damage per second in each phase: 0 means the phase is harmless,
   above 10 means something is unfair or unannounced. `last hit by the bot: no`
   or a "forced" note means the boss could not be damaged by normal play: fix that.
5. Iterate on art and fight together until the screenshots look like a finished
   game: the boss reads at a glance, every attack is visible before it lands, the
   arena has character, nothing flickers or floats.
6. Run everything: `dotnet run --project Tools/SimHost --no-build -- tests` must end
   in `TESTS OK`, and `-- smoke` in `SMOKE OK`.
7. Copy back **only your own files** to `/home/claude/fgu` (same relative paths):
   the boss `.cs`, the pack `.py`, your data fragments. Nothing else.
8. Report: what the fight is (three or four sentences), the bot's numbers, anything
   you could not do, any framework gap you worked around, and the list of files.
