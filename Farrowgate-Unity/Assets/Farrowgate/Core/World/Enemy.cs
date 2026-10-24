// One class runs every regular enemy, every elite and every mini-boss. What
// an enemy is comes from data/enemies.json: a family (how it looks), a
// behaviour (how it fights) and optional elite traits. New enemies are new
// data, not new code; new ways of fighting are a new behaviour here.
//
//   rusher      closes in and strikes                    husks, raiders, spiderlings
//   shooter     keeps its distance and fires (in bursts) spitters, gunners
//   ambusher    lies hidden, then charges                hogs
//   leaper      crouches, then leaps onto you            graft wretches
//   flyer       circles overhead and dives               rooks, bats
//   exploder    walks up and bursts                      bloaters
//   healer      keeps back and mends its friends         hedgemenders
//   summoner    calls up more of its kind                broodkeepers
//   shield      a wall in front, open behind             wardens
//   teleporter  blinks behind you and cuts               flickers
//   stealth     unseen until close                       pale lurkers
//   sniper      a long aim, one heavy shot               longwatches
//   turret      never moves, fires bursts                rivet turrets
//   brute       slow, armoured, slams the ground         bale brutes
//   caster      opens rifts under you                    gatecallers
//
// Elites roll one or more affixes (Hasted, Shielded, Vampiric ...) with their
// own look; the husks' elites are Twinned, as they always were. A mini-boss
// is an enemy with a title, a lair, a special move and a better hoard.
//
// Looks come from a sprite sheet per family, with separate sheets for the
// night-fed, elite and mini-boss variants so each has its own silhouette.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class Enemy : Entity, IFoe
    {
        public float Hp => hp;
        public float MaxHp => maxHp;
        public bool IsBoss => false;
        public bool IsElite => elite || mini;
        public bool IsMiniBoss => mini;
        public float Armor => def != null ? def.armor : 0f;
        float dotShown;

        public readonly string enemyId;
        public EnemyDef def;
        public float hp = 1f, maxHp = 1f;
        public readonly bool elite, isSplit;
        readonly bool startAwake;
        public string state = "idle";
        float stateT, cd, specialT;
        public bool aggro, lurking;
        float stunT, slowT, brk, flash, frozenT;
        Summon taunt;                       // a companion that has drawn this enemy to it (the Bear)
        Vec2 knock, dashDir, wanderDir, velocity, leapFrom, leapTo, aimAt;
        bool dashHit, onWall;
        float wanderT, strafe = 1f, dmgMult = 1f, clock;
        bool night, mini, champion;
        int shotsLeft;
        float shieldHp, shieldMax, healCd, regenT, cloak = 1f, altitude;
        bool exploded, decoy;
        Difficulty diff = new Difficulty();
        public readonly List<string> affixes = new List<string>();
        readonly List<Enemy> brood = new List<Enemy>();

        EnemyArt art;
        string anim = "";
        float animT;
        bool faceLeft;

        public Enemy(string id, bool elite, bool split, bool awake)
        {
            enemyId = id;
            this.elite = elite;
            isSplit = split;
            startAwake = awake;
            steps = true;
            hittable = true;
            isEnemy = true;
        }

        /// The name a mini-boss or a champion goes by.
        public string Title => def == null ? "" : mini ? def.title : champion ? "Champion " + ShortName() : def.name;
        public bool HasAffix(string a) => affixes.Contains(a);
        public bool Cloaked => def != null && def.behaviour == "stealth" && cloak < 0.5f;

        public override void Start()
        {
            def = g.Data.enemies[enemyId];
            mini = def.mini;
            night = g.IsNight();
            diff = map is Floor fl ? fl.Diff : new Difficulty();
            maxHp = def.hp * diff.enemyHp * (1f + 0.5f * (g.PartySize - 1));
            dmgMult *= diff.enemyDamage;
            hitRadius = def.radius;
            if (night)
            {
                // Night-fed variants: tougher and meaner.
                maxHp *= 1.3f;
                dmgMult *= 1.3f;
            }
            if (elite)
            {
                maxHp *= 2.2f;
                dmgMult *= 1.25f;
                hitRadius *= 1.25f;
                RollAffixes();
            }
            if (mini) dmgMult *= 1.1f;
            if (isSplit) maxHp *= 0.5f;
            hp = maxHp;
            if (champion) MakeChampion();
            if ((def.behaviour == "ambusher" || def.behaviour == "stealth") && !startAwake)
            {
                lurking = def.behaviour == "ambusher";
                state = lurking ? "hidden" : "idle";
            }
            if (def.behaviour == "stealth") cloak = 0f;
            if (def.flying) altitude = 14f;
            if (startAwake) aggro = true;
            strafe = g.Rnd.Chance(0.5f) ? 1f : -1f;
            if (mini || !(def.behaviour == "rusher" || def.behaviour == "shooter" || def.behaviour == "ambusher"))
            {
                // the newer kinds do not all strike on the same beat
                specialT = g.Rnd.Range(3f, 5f);
                cd = g.Rnd.Range(0.2f, 1f);
            }

            body = Collider.Circle(pos.x, pos.y - 4, hitRadius * 0.8f, Collider.Enemy, this);
            map.physics.AddDynamic(body);

            string sheet = def.draw;
            if (mini && g.Art.enemies.ContainsKey(sheet + "_mini")) sheet += "_mini";
            else if (elite && g.Art.enemies.ContainsKey(sheet + "_elite")) sheet += "_elite";
            if (night && g.Art.enemies.ContainsKey(sheet + "_night")) sheet += "_night";
            // missing art is a content mistake, never a crash: it is reported and a husk stands in
            if (!g.Art.enemies.TryGetValue(sheet, out art) && !g.Art.enemies.TryGetValue(def.draw, out art))
            {
                g.Report("art for enemy '" + enemyId + "' (" + def.draw + ")", new KeyNotFoundException(def.draw));
                art = g.Art.enemies["husk"];
            }
            Play(lurking ? "hidden" : "idle");
        }

        // ------------------------------------------------------------ elites

        static readonly string[] Affixes = { "hasted", "shielded", "vampiric", "volatile", "thorned", "regenerating" };

        public static string AffixName(string a)
        {
            switch (a)
            {
                case "twinned": return "Twinned";
                case "hasted": return "Hasted";
                case "shielded": return "Shielded";
                case "vampiric": return "Vampiric";
                case "volatile": return "Volatile";
                case "thorned": return "Thorned";
                case "regenerating": return "Regrowing";
            }
            return a;
        }

        static Rgba AffixColor(string a)
        {
            switch (a)
            {
                case "hasted": return Rgba.Hex("9fd6e8");
                case "shielded": return Rgba.Hex("57d6c2");
                case "vampiric": return Rgba.Hex("c0282f");
                case "volatile": return Rgba.Hex("f08a2a");
                case "thorned": return Rgba.Hex("8fc66b");
                case "regenerating": return Rgba.Hex("7fc66b");
            }
            return Rgba.Hex("f4b14b");
        }

        void RollAffixes()
        {
            // the husks have always come apart in two when an elite one dies
            if (def.family == "husk" && def.behaviour == "rusher")
            {
                affixes.Add("twinned");
                if (!(map is Floor f0) || f0.run.floor < 11) return;
            }
            int n = map is Floor fl && fl.run.floor >= 11 ? 2 : 1;
            for (int i = 0; i < n; i++)
            {
                string a = Affixes[g.Rnd.Int(Affixes.Length)];
                if (!affixes.Contains(a)) affixes.Add(a);
            }
            ApplyAffixes();
        }

        void ApplyAffixes()
        {
            if (HasAffix("shielded"))
            {
                shieldMax = maxHp * 0.4f;
                shieldHp = shieldMax;
            }
        }

        /// An Elite Challenge's champion: three affixes and a guaranteed prize.
        /// Asked for before the enemy is in the world, it is made one as it arrives.
        public void MakeChampion()
        {
            champion = true;
            if (def == null) return;
            maxHp *= 1.6f;
            hp = maxHp;
            affixes.Clear();
            while (affixes.Count < 3)
            {
                string a = Affixes[g.Rnd.Int(Affixes.Length)];
                if (!affixes.Contains(a)) affixes.Add(a);
            }
            ApplyAffixes();
            aggro = true;
        }

        float Haste => HasAffix("hasted") ? 1.4f : 1f;

        // ------------------------------------------------------------ the loop

        void Play(string name, bool restart = false)
        {
            if (!art.anims.ContainsKey(name)) name = name == "charge" && art.anims.ContainsKey("attack") ? "attack" : "idle";
            if (name == anim && !restart) return;
            anim = name;
            animT = 0f;
        }

        void Move(float dt)
        {
            if (def.fixedPos) return;
            if (def.flying || state == "leap")
            {
                // over the ground: only the edges of the map hold it
                Vec2 n = pos + velocity * dt;
                n.x = Mth.Clamp(n.x, 40f, map.width * MapBase.T - 40f);
                n.y = Mth.Clamp(n.y, 40f, map.height * MapBase.T - 40f);
                pos = n;
                body.x = pos.x;
                body.y = pos.y - 4;
                onWall = false;
                return;
            }
            Vec2 c = map.physics.Move(new Vec2(body.x, body.y), body.r, velocity * dt, Collider.Solid | Collider.Enemy, body, out var hit);
            onWall = hit != null && (hit.layer & Collider.Solid) != 0;
            body.x = c.x;
            body.y = c.y;
            pos = c + new Vec2(0, 4);
        }

        public override void Step(float dt)
        {
            var pl = map.player;
            if (pl == null || pl.dead) return;
            Vec2 to = pl.pos - pos;
            float dist = to.Length();
            // Far-away enemies sleep. This is the low tick rate from the plan.
            if (dist > 500f && !aggro) return;
            clock += dt;
            flash = Math.Max(0f, flash - dt);
            cd -= dt * Haste;
            slowT = Math.Max(0f, slowT - dt);
            knock = knock.Lerp(Vec2.Zero, Math.Min(1f, 9f * dt));
            Regen(dt, dist);

            if (frozenT > 0f)
            {
                // frozen in place: nothing moves, not even a push
                frozenT -= dt;
                return;
            }
            if (stunT > 0f)
            {
                stunT -= dt;
                velocity = knock;
                Move(dt);
                Animate(dt, to);
                return;
            }
            // a taunting companion draws the ones that fight up close
            taunt = null;
            if (aggro && (def.behaviour == "rusher" || def.behaviour == "brute" || def.behaviour == "leaper" || def.behaviour == "shield" || def.behaviour == "ambusher" || def.behaviour == "stealth"))
            {
                var tz = g.Powers.Taunter(pos);
                if (tz != null)
                {
                    taunt = tz;
                    to = tz.pos - pos;
                    dist = to.Length();
                }
            }

            float spd = def.speed * diff.enemySpeed * (slowT > 0f ? 0.5f : 1f) * (HasAffix("hasted") ? 1.3f : 1f);
            float aggroR = def.aggro * diff.aggro;
            if (map.InFog(pl.pos)) aggroR *= 0.55f;
            if (!aggro && dist < aggroR) Wake();

            Vec2 dirv = dist > 0.01f ? to.Normalized() : Vec2.Right;
            switch (def.behaviour)
            {
                case "rusher": Rusher(dt, pl, dirv, dist, spd); break;
                case "shooter": Shooter(dt, pl, dirv, dist, spd); break;
                case "ambusher": Ambusher(dt, pl, dirv, dist, spd); break;
                case "leaper": Leaper(dt, pl, dirv, dist, spd); break;
                case "flyer": Flyer(dt, pl, dirv, dist, spd); break;
                case "exploder": Exploder(dt, pl, dirv, dist, spd); break;
                case "healer": Healer(dt, pl, dirv, dist, spd); break;
                case "summoner": Summoner(dt, pl, dirv, dist, spd); break;
                case "shield": ShieldBearer(dt, pl, dirv, dist, spd); break;
                case "teleporter": Teleporter(dt, pl, dirv, dist, spd); break;
                case "stealth": Stealth(dt, pl, dirv, dist, spd); break;
                case "sniper": Sniper(dt, pl, dirv, dist, spd); break;
                case "turret": Turret(dt, pl, dirv, dist); break;
                case "brute": Brute(dt, pl, dirv, dist, spd); break;
                case "caster": Caster(dt, pl, dirv, dist, spd); break;
            }
            if (mini && aggro) Special(dt, pl, dirv, dist);
            if (!def.fixedPos) velocity += knock;
            Move(dt);
            Animate(dt, to);
        }

        void Regen(float dt, float dist)
        {
            bool floorRegen = map is Floor fl && fl.mods.Has("regen");
            if (!floorRegen && !HasAffix("regenerating")) return;
            regenT -= dt;
            if (hp >= maxHp || hp <= 0f) return;
            // wounds close on anything left alone for a moment
            if (regenT > 0f) return;
            float rate = HasAffix("regenerating") ? 0.03f : 0.02f;
            hp = Math.Min(maxHp, hp + maxHp * rate * dt);
        }

        void Animate(float dt, Vec2 to)
        {
            bool moving = velocity.Length() > 4f;
            string want = "idle";
            if (lurking) want = "hidden";
            else if (stunT > 0f) want = "hit";
            else if (state == "windup" || state == "aim" || state == "fuse" || state == "cast" || state == "crouch") want = def.behaviour == "ambusher" || def.behaviour == "leaper" || def.behaviour == "brute" ? "windup" : "attack";
            else if (state == "dash" || state == "leap" || state == "dive") want = "charge";
            else if (moving) want = "walk";
            Play(want);
            animT += dt * art.anims[anim].fps * (slowT > 0f ? 0.5f : 1f) * Haste;
            if (state == "dash" || state == "dive") faceLeft = dashDir.x < 0f;
            else if (state == "leap") faceLeft = leapTo.x < leapFrom.x;
            else if (aggro && Math.Abs(to.x) > 2f) faceLeft = to.x < 0f;
            else if (moving && Math.Abs(velocity.x) > 2f) faceLeft = velocity.x < 0f;
        }

        /// Poisoned enemies hit a fifth weaker.
        float Weak() => map.statuses.Has(this, StatusKind.Poison) ? 0.8f : 1f;

        float Dmg => def.damage * dmgMult * Weak();

        void Hit(Player pl, float amount, Vec2 dir, bool melee = true)
        {
            if (taunt != null && !taunt.removed && taunt.pos.DistanceTo(pos) < def.attackRange + 26f)
            {
                taunt.TakeDamage(amount, new HitInfo { hasDir = true, dir = dir, melee = melee, attacker = this });
                return;
            }
            pl.TakeDamage(amount, new HitInfo { hasDir = true, dir = dir, melee = melee, attacker = this });
            if (HasAffix("vampiric")) hp = Math.Min(maxHp, hp + amount * 0.3f);
        }

        public void Wake()
        {
            aggro = true;
            if (lurking)
            {
                lurking = false;
                state = "windup";
                stateT = 0.6f;
                g.Sfx("spit", 0.6f);
                map.bullets.Text(pos + new Vec2(0, -30), "!", Rgba.Hex("e6ab7e"));
            }
        }

        void Wander(float dt, float spd)
        {
            wanderT -= dt;
            if (wanderT <= 0f)
            {
                wanderT = g.Rnd.Range(1f, 3f);
                wanderDir = g.Rnd.Chance(0.6f) ? Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) : Vec2.Zero;
            }
            velocity = wanderDir * spd * 0.3f;
        }

        void Rusher(float dt, Player pl, Vec2 dirv, float dist, float spd)
        {
            if (!aggro)
            {
                Wander(dt, spd);
                return;
            }
            if (state == "windup")
            {
                velocity = Vec2.Zero;
                stateT -= dt * Haste;
                if (stateT <= 0f)
                {
                    if (dist < def.attackRange + 8f) Hit(pl, Dmg, dirv);
                    state = "chase";
                    cd = def.attackCooldown / diff.enemyHaste;
                }
                return;
            }
            velocity = dirv * spd;
            if (dist < def.attackRange && cd <= 0f)
            {
                state = "windup";
                stateT = 0.3f;
                Play("attack", true);
            }
        }

        void FireAt(Player pl, float spread = 0f, float dmgScale = 1f, float speedScale = 1f, Rgba? color = null, float radius = 2f)
        {
            Vec2 from = pos + new Vec2(0, -4 - altitude);
            Vec2 d = (pl.Center() - from).Normalized().Rotated(spread);
            map.bullets.Fire(from + d * (body.r + 1.5f), d * def.projectileSpeed * speedScale, Dmg * dmgScale, def.range + 60f, false, color ?? Rgba.Hex("bdd08a"), 2f, 30f, radius, true);
        }

        void Shooter(float dt, Player pl, Vec2 dirv, float dist, float spd)
        {
            if (!aggro)
            {
                Wander(dt, spd);
                return;
            }
            float pref = def.preferred;
            if (state == "windup")
            {
                velocity = Vec2.Zero;
                stateT -= dt * Haste;
                if (stateT <= 0f)
                {
                    bool gunner = def.burst > 1;
                    FireAt(pl, gunner ? g.Rnd.Range(-0.06f, 0.06f) : 0f, 1f, 1f, gunner ? Rgba.Hex("f7d16d") : (Rgba?)null, gunner ? 1.5f : 2f);
                    g.Sfx(gunner ? "shot" : "spit", gunner ? 1.3f : 1f, gunner ? -8f : 0f);
                    shotsLeft--;
                    if (shotsLeft > 0)
                    {
                        stateT = 0.13f;              // the rest of the burst
                        return;
                    }
                    state = "chase";
                    cd = def.attackCooldown / diff.enemyHaste;
                }
                return;
            }
            if (dist > pref + 20f) velocity = dirv * spd;
            else if (dist < pref - 40f) velocity = -dirv * spd;
            else
            {
                velocity = dirv.Orthogonal() * spd * 0.5f * strafe;
                if (g.Rnd.Float() < dt * 0.5f) strafe = -strafe;
            }
            if (cd <= 0f && dist < def.range)
            {
                state = "windup";
                stateT = 0.5f;
                shotsLeft = def.burst;
                Play("attack", true);
            }
        }

        void Ambusher(float dt, Player pl, Vec2 dirv, float dist, float spd)
        {
            switch (state)
            {
                case "hidden":
                    velocity = Vec2.Zero;
                    break;
                case "windup":
                    velocity = Vec2.Zero;
                    stateT -= dt;
                    dashDir = dirv;
                    if (stateT <= 0f)
                    {
                        state = "dash";
                        stateT = 0.75f;
                        dashHit = false;
                    }
                    break;
                case "dash":
                    velocity = dashDir * def.chargeSpeed * (slowT > 0f ? 0.5f : 1f);
                    stateT -= dt;
                    if (!dashHit && dist < hitRadius + 7f)
                    {
                        dashHit = true;
                        Hit(pl, Dmg, dashDir);
                    }
                    if (stateT <= 0f || onWall)
                    {
                        state = "recover";
                        stateT = 0.9f;
                    }
                    break;
                default:
                    velocity = dirv * spd * (state == "recover" ? 0.4f : 1f);
                    stateT -= dt;
                    if (stateT <= 0f)
                    {
                        if (dist < 140f)
                        {
                            state = "windup";
                            stateT = 0.55f;
                        }
                        else state = "chase";
                    }
                    break;
            }
        }

        // ---- leaper: crouch, then come down on where you were

        void Leaper(float dt, Player pl, Vec2 dirv, float dist, float spd)
        {
            if (!aggro)
            {
                Wander(dt, spd);
                return;
            }
            switch (state)
            {
                case "crouch":
                    velocity = Vec2.Zero;
                    stateT -= dt * Haste;
                    if (stateT <= 0f)
                    {
                        state = "leap";
                        stateT = 0.42f;
                        leapFrom = pos;
                        dashDir = (leapTo - leapFrom).Normalized();
                        dashHit = false;
                    }
                    break;
                case "leap":
                {
                    stateT -= dt;
                    float t = 1f - Mth.Clamp(stateT / 0.42f, 0f, 1f);
                    velocity = (leapTo - leapFrom) / 0.42f;
                    altitude = MathF.Sin(t * Mth.Pi) * 22f;
                    if (stateT <= 0f)
                    {
                        altitude = 0f;
                        state = "recover";
                        stateT = 0.7f;
                        map.zones.Blast(pos, 20f, 0f, Dmg * 1.2f, Rgba.Hex("d37853"));
                        map.bullets.SparkAt(pos, Rgba.Hex("b8985c"), 10);
                        g.Sfx("break", 1.1f, -6f);
                        if (mini) PrunerLanes();
                    }
                    break;
                }
                case "recover":
                    velocity = dirv * spd * 0.3f;
                    stateT -= dt;
                    if (stateT <= 0f) state = "chase";
                    break;
                default:
                    velocity = dirv * spd;
                    if (dist < def.attackRange && cd <= 0f)
                    {
                        Rusher(dt, pl, dirv, dist, spd);
                        return;
                    }
                    if (dist > 40f && dist < 130f && cd <= 0f)
                    {
                        state = "crouch";
                        stateT = 0.5f;
                        leapTo = pl.pos;
                        cd = def.attackCooldown * 2f / diff.enemyHaste;
                        // where it will land, marked
                        map.zones.Add(new Zone { shape = ZoneShape.Circle, pos = leapTo, radius = 20f, warn = 0.9f, live = 0.01f, color = Rgba.Hex("d37853"), tag = "warn" });
                    }
                    break;
            }
        }

        // ---- flyer: circles overhead, dives through you

        void Flyer(float dt, Player pl, Vec2 dirv, float dist, float spd)
        {
            altitude = state == "dive" ? Math.Max(2f, altitude - 60f * dt) : Math.Min(14f, altitude + 30f * dt);
            if (!aggro)
            {
                Wander(dt, spd);
                return;
            }
            switch (state)
            {
                case "windup":
                    velocity = velocity.Lerp(Vec2.Zero, Math.Min(1f, 6f * dt));
                    stateT -= dt * Haste;
                    dashDir = dirv;
                    if (stateT <= 0f)
                    {
                        state = "dive";
                        stateT = 0.6f;
                        dashHit = false;
                        g.Sfx("swing", 1.6f, -6f);
                    }
                    break;
                case "dive":
                    velocity = dashDir * def.chargeSpeed;
                    stateT -= dt;
                    if (!dashHit && dist < hitRadius + 8f)
                    {
                        dashHit = true;
                        Hit(pl, Dmg, dashDir);
                    }
                    if (stateT <= 0f)
                    {
                        state = "circle";
                        cd = def.attackCooldown / diff.enemyHaste;
                    }
                    break;
                default:
                {
                    // circle at a distance, drifting round
                    Vec2 tangent = dirv.Orthogonal() * strafe;
                    float want = 64f;
                    velocity = (tangent * 1f + dirv * Mth.Clamp((dist - want) / 30f, -1f, 1f)).Normalized() * spd;
                    if (g.Rnd.Float() < dt * 0.3f) strafe = -strafe;
                    if (cd <= 0f && dist < 140f)
                    {
                        state = "windup";
                        stateT = 0.45f;
                        Play("attack", true);
                    }
                    break;
                }
            }
        }

        // ---- exploder: walks up, swells, bursts

        void Exploder(float dt, Player pl, Vec2 dirv, float dist, float spd)
        {
            if (!aggro)
            {
                Wander(dt, spd);
                return;
            }
            if (mini)
            {
                // Grandmother Bloat keeps her distance and lets her brood do the walking
                velocity = dist < 110f ? -dirv * spd * 0.6f : dirv * spd * 0.5f;
                return;
            }
            if (state == "fuse")
            {
                velocity = dirv * spd * 0.25f;
                stateT -= dt;
                if (stateT <= 0f) Explode(34f, Dmg * 2.2f);
                return;
            }
            velocity = dirv * spd;
            if (dist < 28f)
            {
                state = "fuse";
                stateT = 0.85f;
                map.zones.Add(new Zone { shape = ZoneShape.Circle, pos = pos, radius = 34f, warn = 0.85f, live = 0.01f, color = Rgba.Hex("f08a2a"), follow = this, tag = "warn" });
                g.Sfx("spit", 0.5f);
            }
        }

        /// Go off: hurts everything near, sets oil burning, and is the end of it.
        void Explode(float radius, float damage)
        {
            if (exploded) return;
            exploded = true;
            Vec2 at = pos;
            map.zones.Add(new Zone { shape = ZoneShape.Circle, pos = at, radius = radius, warn = 0f, live = 0.18f, damage = damage, color = Rgba.Hex("f08a2a"), hitsPlayer = true, hitsEnemies = true, knock = 90f });
            map.bullets.SparkAt(at, Rgba.Hex("f7d16d"), 26);
            g.Sfx("break", 0.6f);
            if (map is Floor fl) fl.OnBlast(at, radius);
            if (hp > 0f)
            {
                hp = 0f;
                Die();
            }
        }

        // ---- healer: keeps back, mends its friends

        void Healer(float dt, Player pl, Vec2 dirv, float dist, float spd)
        {
            if (!aggro)
            {
                Wander(dt, spd);
                return;
            }
            healCd -= dt * Haste;
            // stay away from the player, close to the others
            if (dist < 120f) velocity = -dirv * spd;
            else if (dist > 200f) velocity = dirv * spd * 0.6f;
            else velocity = dirv.Orthogonal() * spd * 0.4f * strafe;
            if (healCd <= 0f)
            {
                Enemy best = null;
                float worst = 0.98f;
                foreach (var e in map.entities)
                {
                    if (!(e is Enemy o) || o == this || o.removed || o.hp <= 0f || o.pos.DistanceSqTo(pos) > 140f * 140f) continue;
                    float frac = o.hp / o.maxHp;
                    if (frac < worst) { worst = frac; best = o; }
                }
                healCd = best != null ? 3.2f : 0.6f;
                if (best != null)
                {
                    float amount = best.maxHp * (mini ? 0.35f : 0.22f);
                    best.hp = Math.Min(best.maxHp, best.hp + amount);
                    map.bullets.ArcBetween(pos + new Vec2(0, -10), best.pos + new Vec2(0, -8), Rgba.Hex("8fc66b"));
                    map.bullets.SparkAt(best.pos + new Vec2(0, -8), Rgba.Hex("8fc66b"), 8);
                    map.bullets.Text(best.pos + new Vec2(0, -34), "+" + Mth.RoundToInt(amount), Rgba.Hex("8fc66b"));
                    state = "cast";
                    stateT = 0.4f;
                    Play("attack", true);
                }
            }
            if (state == "cast")
            {
                stateT -= dt;
                velocity = Vec2.Zero;
                if (stateT <= 0f) state = "chase";
            }
            // a thorn thrown now and then
            if (cd <= 0f && dist < def.range && def.projectileSpeed > 0f)
            {
                FireAt(pl, 0f, 1f, 1f, Rgba.Hex("8fc66b"));
                cd = def.attackCooldown / diff.enemyHaste;
            }
        }

        // ---- summoner: calls up more

        void Summoner(float dt, Player pl, Vec2 dirv, float dist, float spd)
        {
            if (!aggro)
            {
                Wander(dt, spd);
                return;
            }
            brood.RemoveAll(e => e.removed);
            if (dist < 70f) velocity = -dirv * spd;
            else if (dist > 180f) velocity = dirv * spd;
            else velocity = dirv.Orthogonal() * spd * 0.4f * strafe;
            if (state == "cast")
            {
                velocity = Vec2.Zero;
                stateT -= dt;
                if (stateT <= 0f)
                {
                    int n = mini ? 4 : 2 + g.Rnd.RangeInt(0, 1);
                    for (int i = 0; i < n && brood.Count < (mini ? 10 : 6); i++)
                        if (g.Data.enemies.ContainsKey(def.summon))
                            brood.Add(map.SpawnEnemy(def.summon, pos + Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) * 14f, false, false, true));
                    map.bullets.SparkAt(pos, Rgba.Hex("b072e0"), 12);
                    state = "chase";
                }
                return;
            }
            if (cd <= 0f && brood.Count < (mini ? 10 : 6))
            {
                state = "cast";
                stateT = 0.8f;
                cd = def.attackCooldown / diff.enemyHaste;
                Play("attack", true);
                g.Sfx("spit", 0.7f, -3f);
            }
            if (dist < def.attackRange + 4f && cd <= def.attackCooldown * 0.5f) Hit(pl, Dmg * dt * 2f, dirv);
        }

        // ---- shield-bearer: a wall in front

        Vec2 Facing => faceLeft ? Vec2.Left : Vec2.Right;

        void ShieldBearer(float dt, Player pl, Vec2 dirv, float dist, float spd)
        {
            if (!aggro)
            {
                Wander(dt, spd);
                return;
            }
            switch (state)
            {
                case "windup":
                    velocity = Vec2.Zero;
                    stateT -= dt * Haste;
                    dashDir = dirv;
                    if (stateT <= 0f)
                    {
                        state = "dash";
                        stateT = 0.32f;
                        dashHit = false;
                    }
                    break;
                case "dash":
                    velocity = dashDir * def.chargeSpeed;
                    stateT -= dt;
                    if (!dashHit && dist < hitRadius + 10f)
                    {
                        dashHit = true;
                        Hit(pl, Dmg * 1.3f, dashDir);
                    }
                    if (stateT <= 0f || onWall)
                    {
                        state = "recover";
                        stateT = 0.8f;
                        cd = def.attackCooldown / diff.enemyHaste;
                    }
                    break;
                case "recover":
                    velocity = Vec2.Zero;
                    stateT -= dt;
                    if (stateT <= 0f) state = "chase";
                    break;
                default:
                    velocity = dirv * spd;
                    if (dist < def.attackRange && cd <= 0f)
                    {
                        state = "windup";
                        stateT = 0.6f;
                        Play("attack", true);
                    }
                    else if (dist < 90f && cd <= 0f && def.chargeSpeed > 0f)
                    {
                        state = "windup";
                        stateT = 0.7f;
                    }
                    break;
            }
        }

        // ---- teleporter: blinks behind you

        void Teleporter(float dt, Player pl, Vec2 dirv, float dist, float spd)
        {
            if (!aggro)
            {
                Wander(dt, spd);
                return;
            }
            switch (state)
            {
                case "cast":
                    // shimmering where it is about to be
                    velocity = Vec2.Zero;
                    stateT -= dt * Haste;
                    if (stateT <= 0f)
                    {
                        map.bullets.SparkAt(pos, Rgba.Hex("b072e0"), 10);
                        pos = aimAt;
                        body.x = pos.x;
                        body.y = pos.y - 4;
                        map.bullets.SparkAt(pos, Rgba.Hex("b072e0"), 14);
                        g.Sfx("gate", 1.8f, -8f);
                        state = "windup";
                        stateT = 0.32f;
                        Play("attack", true);
                    }
                    break;
                case "windup":
                    velocity = Vec2.Zero;
                    stateT -= dt * Haste;
                    if (stateT <= 0f)
                    {
                        if (dist < def.attackRange + 10f) Hit(pl, Dmg, dirv);
                        state = "chase";
                        cd = def.attackCooldown / diff.enemyHaste;
                    }
                    break;
                default:
                    velocity = dist > 120f ? dirv * spd : dirv.Orthogonal() * spd * strafe;
                    if (cd <= 0f && dist < 220f)
                    {
                        // somewhere just behind the player that it can stand on
                        Vec2 back = pl.pos - pl.aim * 22f;
                        if (map.physics.Blocked(back, 6f, Collider.Solid)) back = pl.pos + dirv.Orthogonal() * 26f;
                        if (!map.physics.Blocked(back, 6f, Collider.Solid))
                        {
                            aimAt = back;
                            state = "cast";
                            stateT = 0.45f;
                            map.zones.Add(new Zone { shape = ZoneShape.Circle, pos = back, radius = 10f, warn = 0.45f, live = 0.01f, color = Rgba.Hex("b072e0"), tag = "warn" });
                        }
                        else cd = 0.5f;
                    }
                    break;
            }
        }

        // ---- stealth: unseen until close

        void Stealth(float dt, Player pl, Vec2 dirv, float dist, float spd)
        {
            bool reveal = state == "windup" || state == "recover" || dist < 54f || flash > 0f || stunT > 0f;
            cloak = Mth.Clamp(cloak + (reveal ? 4f : -0.6f) * dt, 0f, 1f);
            if (!aggro)
            {
                Wander(dt, spd);
                return;
            }
            switch (state)
            {
                case "windup":
                    velocity = Vec2.Zero;
                    stateT -= dt * Haste;
                    dashDir = dirv;
                    if (stateT <= 0f)
                    {
                        state = "dash";
                        stateT = 0.25f;
                        dashHit = false;
                    }
                    break;
                case "dash":
                    velocity = dashDir * def.chargeSpeed;
                    stateT -= dt;
                    if (!dashHit && dist < hitRadius + 8f)
                    {
                        dashHit = true;
                        // a blow from nowhere lands harder
                        Hit(pl, Dmg * (cloak < 0.6f ? 1.5f : 1f), dashDir);
                    }
                    if (stateT <= 0f || onWall)
                    {
                        state = "recover";
                        stateT = 1.4f;
                        cd = def.attackCooldown / diff.enemyHaste;
                    }
                    break;
                case "recover":
                    // backs off to fade again
                    velocity = -dirv * spd;
                    stateT -= dt;
                    if (stateT <= 0f) state = "chase";
                    break;
                default:
                    velocity = dirv * spd;
                    if (dist < 64f && cd <= 0f)
                    {
                        state = "windup";
                        stateT = 0.35f;
                        Play("attack", true);
                    }
                    break;
            }
        }

        // ---- sniper: a long aim, one heavy shot

        void Sniper(float dt, Player pl, Vec2 dirv, float dist, float spd)
        {
            if (!aggro)
            {
                Wander(dt, spd);
                return;
            }
            if (state == "aim")
            {
                velocity = Vec2.Zero;
                stateT -= dt * Haste;
                // tracks you until the last moment, then holds
                if (stateT > 0.28f) aimAt = pl.Center();
                if (stateT <= 0f)
                {
                    Vec2 from = pos + new Vec2(0, -6);
                    Vec2 d = (aimAt - from).Normalized();
                    int shots = mini ? 3 : 1;
                    for (int i = 0; i < shots; i++)
                    {
                        Vec2 dd = d.Rotated((i - (shots - 1) * 0.5f) * 0.16f);
                        map.bullets.Fire(new Bullets.Shot { pos = from + dd * 8f, vel = dd * def.projectileSpeed, dmg = Dmg, left = def.range + 80f, fromPlayer = false, color = Rgba.Hex("ff4a6a"), radius = 2f, pellet = true });
                    }
                    g.Sfx("shot", 0.7f);
                    state = "relocate";
                    stateT = 1.2f;
                    wanderDir = dirv.Orthogonal() * (g.Rnd.Chance(0.5f) ? 1f : -1f);
                    cd = def.attackCooldown / diff.enemyHaste;
                }
                return;
            }
            if (state == "relocate")
            {
                velocity = wanderDir * spd;
                stateT -= dt;
                if (stateT <= 0f) state = "chase";
                return;
            }
            float pref = def.preferred;
            if (dist > pref + 30f) velocity = dirv * spd;
            else if (dist < pref - 50f) velocity = -dirv * spd;
            else velocity = Vec2.Zero;
            if (cd <= 0f && dist < def.range)
            {
                state = "aim";
                stateT = 1.25f;
                aimAt = pl.Center();
                g.Sfx("reload", 0.7f, -6f);
            }
        }

        // ---- turret: never moves

        void Turret(float dt, Player pl, Vec2 dirv, float dist)
        {
            velocity = Vec2.Zero;
            if (!aggro) return;
            if (state == "windup")
            {
                stateT -= dt * Haste;
                if (stateT <= 0f)
                {
                    FireAt(pl, g.Rnd.Range(-0.05f, 0.05f), 1f, 1f, Rgba.Hex("f7d16d"), 1.5f);
                    g.Sfx("shot", 1.5f, -10f);
                    if (--shotsLeft > 0) stateT = 0.12f;
                    else
                    {
                        state = "idle";
                        cd = def.attackCooldown / diff.enemyHaste;
                    }
                }
                return;
            }
            if (cd <= 0f && dist < def.range)
            {
                state = "windup";
                stateT = 0.55f;
                shotsLeft = def.burst;
                Play("attack", true);
            }
        }

        // ---- brute: slow, armoured, slams

        void Brute(float dt, Player pl, Vec2 dirv, float dist, float spd)
        {
            if (!aggro)
            {
                Wander(dt, spd);
                return;
            }
            if (state == "windup")
            {
                velocity = Vec2.Zero;
                stateT -= dt * Haste;
                if (stateT <= 0f)
                {
                    state = "recover";
                    stateT = 0.7f;
                    map.bullets.SparkAt(aimAt, Rgba.Hex("b8985c"), 14);
                    g.Sfx("break", 0.6f);
                    if (mini) map.zones.Wave(aimAt, 10f, 110f, 1.1f, Dmg * 0.8f, Rgba.Hex("d9b45a"), g.Rnd.Float() * Mth.Tau, 0.9f);
                }
                return;
            }
            if (state == "recover")
            {
                velocity = Vec2.Zero;
                stateT -= dt;
                if (stateT <= 0f) state = "chase";
                return;
            }
            velocity = dirv * spd;
            if (dist < def.attackRange + 14f && cd <= 0f)
            {
                state = "windup";
                stateT = 0.85f;
                aimAt = pos + dirv * 18f;
                map.zones.Add(new Zone { shape = ZoneShape.Circle, pos = aimAt, radius = 30f, warn = 0.85f, live = 0.18f, damage = Dmg * 1.6f, color = Rgba.Hex("d9b45a"), knock = 80f });
                cd = def.attackCooldown / diff.enemyHaste;
                Play("windup", true);
            }
        }

        // ---- caster: opens rifts under you

        void Caster(float dt, Player pl, Vec2 dirv, float dist, float spd)
        {
            if (!aggro)
            {
                Wander(dt, spd);
                return;
            }
            if (state == "cast")
            {
                velocity = Vec2.Zero;
                stateT -= dt * Haste;
                if (stateT <= 0f) state = "chase";
                return;
            }
            // too close: step away through a rift of its own
            if (dist < 60f && specialT <= 0f && !mini)
            {
                Vec2 away = pos - dirv * 90f;
                if (!map.physics.Blocked(away, 6f, Collider.Solid))
                {
                    map.bullets.SparkAt(pos, Rgba.Hex("4fc7b4"), 10);
                    pos = away;
                    body.x = pos.x;
                    body.y = pos.y - 4;
                    specialT = 4f;
                }
            }
            specialT -= dt;
            velocity = dist < def.preferred - 30f ? -dirv * spd : dist > def.preferred + 30f ? dirv * spd : dirv.Orthogonal() * spd * 0.5f * strafe;
            if (cd <= 0f && dist < def.range)
            {
                // three rifts in a line toward the player, opening in turn
                for (int i = 0; i < 3; i++)
                {
                    Vec2 at = pl.pos + dirv * (i - 1) * 26f + new Vec2(g.Rnd.Range(-6f, 6f), g.Rnd.Range(-6f, 6f));
                    map.zones.Add(new Zone { shape = ZoneShape.Circle, pos = at, radius = 16f, warn = 0.9f + i * 0.18f, live = 0.2f, damage = Dmg, color = Rgba.Hex("4fc7b4") });
                }
                state = "cast";
                stateT = 0.7f;
                cd = def.attackCooldown / diff.enemyHaste;
                Play("attack", true);
                g.Sfx("gate", 1.4f, -8f);
            }
        }

        // ------------------------------------------------------------ mini-boss specials

        void Special(float dt, Player pl, Vec2 dirv, float dist)
        {
            specialT -= dt * Haste;
            if (specialT > 0f) return;
            specialT = g.Rnd.Range(6f, 8.5f) / diff.enemyHaste;
            var fl = map as Floor;
            switch (def.special)
            {
                case "murder":
                    // the Rook King calls the flock down
                    for (int i = 0; i < 4; i++) map.SpawnEnemy("crow_flock", pos + Vec2.FromAngle(i * Mth.Tau / 4f) * 20f, false, true, true);
                    g.Toast(def.title + " calls the flock.");
                    break;
                case "brood_bloat":
                    for (int i = 0; i < 3; i++) map.SpawnEnemy("bloater", pos + Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) * 18f, false, true, true);
                    map.zones.Pool(pos, 34f, 5f, 7f * diff.enemyDamage, Rgba.Hex("a6c23a"), 0.8f, 0.8f, "hazard");
                    break;
                case "roots":
                    // Hedgemother: roots under the player, and a graft to mend
                    map.zones.Add(new Zone { shape = ZoneShape.Circle, pos = pl.pos, radius = 24f, warn = 0.7f, live = 2.2f, dps = 7f * diff.enemyDamage, slow = 0.3f, color = Rgba.Hex("8fc66b"), sprite = "b_rootbed_snare", tag = "hazard" });
                    map.SpawnEnemy("graft_husk", pos + new Vec2(14, 0), false, true, true);
                    break;
                case "shockwave":
                    map.zones.Wave(pos, 12f, 120f, 1.3f, Dmg * 0.9f, Rgba.Hex("d9b45a"), dirv.Angle() + Mth.Pi, 0.8f);
                    break;
                case "volley":
                    // Deadeye Mag: a fan of shots, then she is somewhere else
                    for (int i = -2; i <= 2; i++) FireAt(pl, i * 0.13f, 0.7f, 1.1f, Rgba.Hex("ff4a6a"));
                    state = "relocate";
                    stateT = 1.4f;
                    wanderDir = dirv.Orthogonal() * strafe;
                    break;
                case "webs":
                    for (int i = 0; i < 3; i++)
                        map.zones.Add(new Zone { shape = ZoneShape.Circle, pos = pl.pos + Vec2.FromAngle(i * 2.1f) * 30f, radius = 22f, warn = 0.5f, live = 4f, slow = 0.4f, color = Rgba.Hex("e6dcc4"), quiet = true, sprite = "b_hollow_web", tag = "hazard" });
                    break;
                case "decoys":
                    // Nobody: two of it that are not it
                    if (hp < maxHp * 0.7f)
                        for (int i = 0; i < 2; i++)
                        {
                            var d = map.SpawnEnemy(enemyId == "nobody" && g.Data.enemies.ContainsKey("cave_lurker") ? "cave_lurker" : enemyId, pos + Vec2.FromAngle(i * Mth.Pi + 1f) * 30f, false, true, true);
                            d.decoy = true;
                        }
                    break;
                case "ring":
                    // the Last Warden: a ring with one way through, and runes to finish
                    map.zones.Wave(pos, 10f, 95f, 1.5f, Dmg, Rgba.Hex("b072e0"), g.Rnd.Float() * Mth.Tau, 0.7f);
                    for (int i = 0; i < 3; i++)
                        map.zones.Blast(pl.pos + Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) * g.Rnd.Range(10f, 50f), 20f, 1.1f + i * 0.2f, Dmg, Rgba.Hex("b072e0"));
                    break;
                case "barrage":
                    // Gatecaller Prime: six rifts round the player, and a flicker through each of two
                    for (int i = 0; i < 6; i++)
                        map.zones.Blast(pl.pos + Vec2.FromAngle(i * Mth.Tau / 6f) * 34f, 18f, 1.0f, Dmg, Rgba.Hex("4fc7b4"));
                    if (g.Data.enemies.ContainsKey("flicker"))
                        for (int i = 0; i < 2; i++) map.SpawnEnemy("flicker", pos + Vec2.FromAngle(i * Mth.Pi) * 20f, false, true, true);
                    break;
            }
            if (fl != null) g.Sfx("gate", 0.8f, -4f);
        }

        void PrunerLanes()
        {
            // the Pruner lands and three blades sweep out from it
            for (int i = 0; i < 3; i++)
            {
                Vec2 d = Vec2.FromAngle(i * Mth.Tau / 3f + g.Rnd.Float());
                map.zones.Lane(pos, pos + d * 110f, 12f, 0.55f, Dmg, Rgba.Hex("d37853"));
            }
        }

        // ------------------------------------------------------------ being hit

        /// Frozen in place (the Spatial Slash). The caller has already scaled it for elites.
        public void Freeze(float seconds)
        {
            if (def == null || hp <= 0f) return;
            frozenT = Math.Max(frozenT, seconds);
            state = "chase";
            velocity = Vec2.Zero;
            knock = Vec2.Zero;
        }

        public bool Frozen => frozenT > 0f;
        public void Slow(float seconds) { slowT = Math.Max(slowT, seconds); }

        /// Seen, whatever it is hiding in (a crow's eyes).
        public void Reveal()
        {
            if (def == null) return;
            if (def.behaviour == "stealth") cloak = Math.Max(cloak, 0.7f);
        }

        /// Knock it senseless for a moment (a bell, a heavy blow).
        public void Stun(float seconds)
        {
            if (mini) seconds *= 0.4f;
            stunT = Math.Max(stunT, seconds);
        }

        /// Push the enemy along (a rift, a blast). Fades like a knock-back.
        public void Shove(Vec2 v) { if (def != null && !def.fixedPos && frozenT <= 0f) knock = v * diff.knock; }

        public override void TakeDamage(float amount, HitInfo info)
        {
            // not in the world yet (spawned this tick), or already dead
            if (def == null || hp <= 0f) return;
            regenT = 3f;
            if (decoy)
            {
                // a copy that was never really there
                map.bullets.SparkAt(pos, Rgba.Hex("b072e0"), 10);
                hp = 0f;
                Remove();
                return;
            }
            if (info.dot)
            {
                // bleeding, burning, poison: quiet damage, shown in small totals
                hp -= amount;
                dotShown += amount;
                if (dotShown >= 6f)
                {
                    map.bullets.Text(pos + new Vec2(0, -30), Mth.RoundToInt(dotShown).ToString(), Rgba.Hex("d37853"));
                    dotShown = 0f;
                }
                if (!aggro) Wake();
                if (hp <= 0f) Die();
                return;
            }
            if (!aggro)
            {
                Wake();
                amount *= 1.5f;      // caught unaware
            }
            float a = amount;
            // its element (see Combat/Elements.cs for the order a hit is worked out in)
            float em = g.Data.elements.ForEnemy(def, info.element);
            if (em != 1f)
            {
                a *= em;
                g.Discover(def.id, info.element, em, pos + new Vec2(0, -48));
                if (a <= 0f)
                {
                    flash = 0.05f;
                    if (g.Rnd.Chance(0.3f)) map.bullets.Text(pos + new Vec2(0, -36), "immune", Rgba.Hex("b7a693"));
                    return;
                }
            }
            if (def.armor > 0f) a *= 1f - def.armor * (1f - Mth.Clamp(info.pen, 0f, 1f));
            // a shield-bearer's shield turns aside what comes at its face
            if (def.shield > 0f && !info.guardBreak && info.hasDir && stunT <= 0f && state != "recover" && info.dir.Dot(Facing) < -0.45f)
            {
                a *= 1f - def.shield * (1f - Mth.Clamp(info.pen, 0f, 1f) * 0.5f);
                map.bullets.SparkAt(pos + Facing * 8f + new Vec2(0, -8), Rgba.Hex("dfe6ee"), 4);
                if (g.Rnd.Chance(0.3f)) map.bullets.Text(pos + new Vec2(0, -40), "blocked", Rgba.Hex("dfe6ee"));
            }
            if (stunT > 0f && IsElite) a *= 1.5f;
            if (shieldHp > 0f)
            {
                float take = Math.Min(shieldHp, a);
                shieldHp -= take;
                a -= take;
                map.bullets.SparkAt(pos + new Vec2(0, -8), Rgba.Hex("57d6c2"), 3);
                if (shieldHp <= 0f) map.bullets.Text(pos + new Vec2(0, -46), "barrier broken", Rgba.Hex("57d6c2"));
            }
            hp -= a;
            flash = 0.1f;
            if (info.hasDir && !def.fixedPos) knock = info.dir * (info.hasKnock ? info.knock : 30f) * (IsElite ? 0.5f : 1f) * (mini ? 0.4f : 1f) * diff.knock;
            if (info.slow) slowT = 2.5f;
            if (HasAffix("thorned") && info.melee && map.player != null)
            {
                float back = a * 0.15f;
                var pl = map.player;
                map.Defer(() => { if (!pl.dead) pl.TakeDamage(back, new HitInfo { dot = true }); });
            }
            if (IsElite)
            {
                brk += (info.hasBrk ? info.brk : 2f) * (mini ? 0.8f : 1.6f);
                if (brk >= 100f)
                {
                    brk = 0f;
                    stunT = mini ? 1.6f : 2.5f;
                    g.Sfx("break");
                    map.bullets.Text(pos + new Vec2(0, -46), "BROKEN", Rgba.Hex("f7d16d"));
                }
            }
            if (info.crit) map.bullets.Text(pos + new Vec2(0, -40), Mth.RoundToInt(a) + "!", Rgba.Hex("f2643a"));
            else if (!string.IsNullOrEmpty(info.element)) map.bullets.Text(pos + new Vec2(0, -36), Mth.RoundToInt(a).ToString(), PowerArt.Light(g, info.element));
            else map.bullets.Text(pos + new Vec2(0, -36), Mth.RoundToInt(a).ToString(), info.melee ? Rgba.Hex("f4b14b") : Rgba.Hex("fbf9f2"));
            g.Sfx("hit", 1f, -4f);
            if (hp <= 0f) Die();
        }

        void Die()
        {
            if (removed) return;
            g.Sfx("kill");
            // the death animation outlives the enemy
            map.corpses.Add(new Corpse { art = art, anim = art.anims["death"], pos = pos, flip = faceLeft });
            bool richer = IsElite || champion;
            foreach (var l in def.loot)
            {
                if (g.Rnd.Float() <= l.chance * (richer ? 1.5f : 1f))
                {
                    int n = g.Rnd.RangeInt(l.min, l.max);
                    if (richer) n *= 2;
                    if (l.id == "tallies") n = Mth.RoundToInt(n * diff.money);
                    map.SpawnPickup(l.id, n, pos);
                }
            }
            var gf = map as Floor;
            if (mini && gf != null) g.Rewards.MiniBossDefeated(gf, this);
            // gear: rarely from the rank and file, more often from elites
            else if (gf != null && !isSplit && g.Rnd.Chance(IsElite ? 0.14f : 0.012f))
            {
                var gear = g.Drops.Random(gf.run.floor, IsElite ? DropSource.Elite : DropSource.Common);
                if (gear != null) g.Drops.Spawn(map, gear, pos);
            }
            if (HasAffix("twinned") && !isSplit)
            {
                // Twinned: it comes apart into two lesser copies
                for (int i = 0; i < 2; i++)
                    map.SpawnEnemy(enemyId, pos + new Vec2(-8 + 16 * i, 0), false, true, true);
            }
            if (map.player != null && !mini) map.player.S.AddXp(Mth.RoundToInt(def.xp * diff.xp * (IsElite ? 3 : 1)));
            if (IsElite && g.Run != null) g.Run.eliteKills++;
            // what dies volatile bursts a moment later
            bool burst = !exploded && (HasAffix("volatile") || (gf != null && gf.mods.Has("volatile")) || def.behaviour == "exploder");
            if (burst)
            {
                Vec2 at = pos;
                float dmg = def.behaviour == "exploder" ? Dmg * 1.4f : 14f * diff.enemyDamage;
                map.zones.Add(new Zone
                {
                    shape = ZoneShape.Circle, pos = at, radius = def.behaviour == "exploder" ? 30f : 24f, warn = def.behaviour == "exploder" ? 0.4f : 0.7f, live = 0.18f,
                    damage = dmg, color = Rgba.Hex("f08a2a"), hitsPlayer = true, hitsEnemies = true, knock = 70f,
                    onFire = z => { if (map is Floor bf) bf.OnBlast(at, z.radius); map.bullets.SparkAt(at, Rgba.Hex("f7d16d"), 18); },
                });
            }
            g.OnEnemyKilled(this);
            Remove();
        }

        string ShortName()
        {
            var parts = def.name.Split(' ');
            return parts[parts.Length - 1];
        }

        // ------------------------------------------------------------ drawing

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            var a = art.anims[anim];
            int fr = (int)animT;
            fr = a.loop ? fr % a.count : Math.Min(fr, a.count - 1);
            float alpha = def.behaviour == "stealth" ? 0.12f + 0.88f * cloak : 1f;
            if (!lurking && alpha > 0.5f)
            {
                if (def.draw == "hog") r.Sprite(g.Art.Shadows, 34, 0, 28, 10, p.x, p.y, 14, 5);
                else if (art.frameW >= 56) r.Sprite(g.Art.Shadows, 34, 0, 28, 10, p.x, p.y, 14, 5);
                else r.Sprite(g.Art.Shadows, 14, 0, 18, 7, p.x, p.y, 9, 3);
            }
            if (IsElite && !lurking) DrawAura(f, p);
            art.Cell(a.start + fr, out float cx, out float cy);
            float lift = MathF.Round(altitude);
            var tint = isSplit ? new Rgba(0.82f, 0.86f, 1f) : decoy ? new Rgba(0.8f, 0.7f, 1f, 0.8f) : Rgba.White;
            if (alpha < 1f)
            {
                // a lurker is a shimmer until it is close
                float s = 0.12f + 0.88f * cloak;
                tint = new Rgba(0.75f, 0.85f, 0.95f, s);
            }
            var q = new Quad
            {
                sheet = art.sheet, sx = cx, sy = cy, sw = art.frameW, sh = art.frameH,
                x = p.x, y = p.y - lift, px = faceLeft ? art.frameW - art.originX : art.originX, py = art.originY, w = art.frameW, h = art.frameH,
                flipX = faceLeft, tint = tint,
            };
            if (flash > 0f) q.flash = new Rgba(1, 1, 1, 0.9f);
            if (frozenT > 0f) q.tint = new Rgba(0.65f, 0.75f, 1f, tint.a);
            r.Add(q);
            if (frozenT > 0f)
            {
                // shards of stilled space round it, and the time left
                int ly = r.layer;
                r.layer = Layers.Fx;
                for (int i = 0; i < 4; i++)
                {
                    float ang = i * Mth.Tau / 4f + 0.4f;
                    r.Rect(MathF.Round(p.x + MathF.Cos(ang) * (hitRadius + 3f)), MathF.Round(p.y - 8 + MathF.Sin(ang) * 6f), 1, 2, Rgba.Hex("e6c8ff"));
                }
                r.layer = ly;
            }
            if (lurking) return;

            // health, break meter, name plates and telegraphs
            r.layer = Layers.EntityUi;
            r.key = 0;
            float top = p.y - lift - art.originY - 4f;
            if (state == "windup" && (def.behaviour == "ambusher" || def.behaviour == "shield" || def.behaviour == "stealth"))
            {
                // the charge line, as a row of marks
                Vec2 o = p + new Vec2(0, -6);
                for (int i = 0; i < 9; i++)
                {
                    Vec2 m = (o + dashDir * (10f + i * 6f)).Round();
                    r.Rect(m.x - 1, m.y - 1, 2, 2, new Rgba(0.9f, 0.3f, 0.2f, 0.9f - i * 0.08f));
                }
            }
            if (state == "aim")
            {
                // the long aim: a thin red line that steadies before the shot
                Vec2 from = p + new Vec2(0, -6);
                Vec2 d = (aimAt - from);
                float len = Math.Min(d.Length(), def.range + 40f);
                Vec2 n = d.Normalized();
                float lock_ = stateT <= 0.28f ? 1f : 0.45f;
                for (float t = 6f; t < len; t += 3f)
                {
                    Vec2 m = (from + n * t).Round();
                    r.Rect(m.x, m.y, 1, 1, new Rgba(1f, 0.29f, 0.42f, lock_ * (stateT <= 0.28f && (int)(clock * 20f) % 2 == 0 ? 1f : 0.7f)));
                }
            }
            if (cloak < 0.5f && def.behaviour == "stealth") return;
            if (mini)
            {
                r.TextCentered(def.title, p.x, top - 16, Rgba.Hex("f2643a"));
                r.Bar(new RectF(p.x - 20, top - 6, 40, 5), hp / maxHp, "fill_hp", "bar_thin");
                r.Bar(new RectF(p.x - 20, top, 40, 3), brk / 100f, "fill_xp", "bar_thin");
            }
            else if (IsElite)
            {
                string label = champion ? "Champion " + ShortName() : affixes.Count > 0 ? AffixName(affixes[0]) + " " + ShortName() : ShortName();
                r.TextCentered(label, p.x, top - 15, champion ? Rgba.Hex("b072e0") : Rgba.Hex("f4b14b"));
                r.Bar(new RectF(p.x - 11, top - 5, 22, 4), brk / 100f, "fill_xp", "bar_thin");
            }
            if (!mini && hp < maxHp) r.Bar(new RectF(p.x - 11, top, 22, 4), hp / maxHp, "fill_hp", "bar_thin");
            if (shieldHp > 0f) r.Bar(new RectF(p.x - 11, top + 5, 22, 2), shieldHp / shieldMax, "fill_xp", "bar_thin");
            if (stunT > 0f)
            {
                for (int i = 0; i < 3; i++)
                {
                    float ang = clock * 5f + i * Mth.Tau / 3f;
                    r.Ui("pip_on", MathF.Round(p.x + MathF.Cos(ang) * 8f - 2f), MathF.Round(top - 8f + MathF.Sin(ang) * 3f - 2f));
                }
            }
        }

        /// Elites wear their affixes: a ring on the ground and a mote or two of its colour.
        void DrawAura(Frame f, Vec2 p)
        {
            var r = f.world;
            int layer = r.layer;
            float key = r.key;
            r.layer = Layers.Decal;
            r.key = 0;
            string first = affixes.Count > 0 ? affixes[affixes.Count - 1] : "";
            var c = mini ? Rgba.Hex("f2643a") : champion ? Rgba.Hex("b072e0") : AffixColor(first);
            float pulse = 0.5f + 0.5f * MathF.Sin(clock * 4f);
            float rx = hitRadius + 5f + (mini ? 6f : 0f);
            r.Disc(p.x, p.y, rx, rx * 0.42f, c.WithA(0.18f + 0.12f * pulse));
            r.layer = Layers.Fx;
            for (int i = 0; i < affixes.Count + (mini ? 2 : 0); i++)
            {
                float t = Mth.Fmod(clock * 0.8f + i * 0.37f, 1f);
                float ax = p.x + MathF.Sin(i * 2.4f + clock * 2f) * (rx - 2f);
                var col = i < affixes.Count ? AffixColor(affixes[i]) : c;
                r.Rect(MathF.Round(ax), MathF.Round(p.y - 4 - t * 26f), 1, 1, col.WithA(1f - t));
            }
            r.layer = layer;
            r.key = key;
            if (HasAffix("shielded") && shieldHp > 0f) f.Light(p + new Vec2(0, -10), Rgba.Hex("57d6c2"), 26f, 0.35f);
            if (mini) f.Light(p + new Vec2(0, -14), c, 40f, 0.35f);
        }
    }
}
