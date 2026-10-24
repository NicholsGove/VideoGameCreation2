// The player: movement, dodge roll, guns with clean reload, three-hit melee,
// and the tool and build actions used at home.
//
// Input arrives as an InputState (a plain snapshot of sticks and buttons)
// and is turned into calls on the map (till, plant, place). In co-op the
// same snapshots travel from each client to the host, which is why nothing
// here reads a device directly.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public enum Act
    {
        Fire, Melee, Dodge, Sprint, Reload, Interact, Swap, Heal, Anchor, Build, Inventory, Pause,
        Ability1, Ability2, Ability3,
        SlotNext, SlotPrev, Slot1, Slot2, Slot3, Slot4, Slot5, Slot6, Slot7,
        UiUp, UiDown, UiLeft, UiRight, UiAccept, UiCancel, Click, Backspace, Fullscreen,
        Power, Ultimate, Hybrid, ClassSwitch,          // class superpowers
        Command, Fusion, Form,                         // companion orders, elemental fusion, awakened form
        Count
    }

    /// One snapshot of the controls.
    public sealed class InputState
    {
        public Vec2 move;                 // left stick or WASD, length up to 1
        public Vec2 aimStick;             // right stick
        public Vec2 mouseUi;              // pointer in screen pixels of the low-resolution picture
        public Vec2 mouseWorld;           // the same point in the world (filled in by the game)
        public bool usingGamepad;
        public float wheel;               // UI scrolling, positive = down
        public string text = "";          // characters typed this tick
        public string lastKey = "";       // the keyboard key that went down this tick (for rebinding)
        public string padKind = "xbox";   // the controller in use: "xbox" (every Xbox and most others), "ps4" or "ps5"
        public readonly bool[] held = new bool[(int)Act.Count];
        public readonly bool[] pressed = new bool[(int)Act.Count];

        public bool Held(Act a) => held[(int)a];
        public bool Pressed(Act a) => pressed[(int)a];

        public void ClearPressed()
        {
            Array.Clear(pressed, 0, pressed.Length);
            wheel = 0;
            text = "";
        }

        /// Press and hold an action (used by tests and replays).
        public void Press(Act a)
        {
            held[(int)a] = true;
            pressed[(int)a] = true;
        }

        public void Release(Act a) { held[(int)a] = false; }
    }

    public struct HotSlot
    {
        public string kind;      // "gun", "empty", "tool", "seed"
        public int slot;
        public string id;
    }

    public sealed partial class Player : Entity
    {
        /// Bullets travel on the ground plane and are drawn this many pixels
        /// higher, so they leave the gun and strike bodies rather than feet.
        public const float ShotHeight = 9f;
        const float Radius = 4.5f;

        public PlayerState S;
        public InputState input = new InputState();
        public Vec2 velocity;
        public Vec2 aim = Vec2.Right;
        public float stamina = 100f;
        float stamDelay;
        public float rollT;
        public float boonHasteT;            // Quickening Bone: faster for a moment after a kill
        Vec2 rollDir;
        float rollCd;
        public float invuln;
        float fireCd;
        public bool reloading;
        public float reloadT, reloadTotal = 1f;
        bool reloadTried;
        public float cleanBonusT;
        public float swingT;
        bool swingHitDone = true;
        float swingTotal = 0.28f;
        int combo;
        float comboWindow;
        float hurtFlash;
        public float shake;
        bool sprintOn;
        public Vec2 camShake;
        public bool dead;
        public bool buildMode;
        public int buildSel;
        public string prompt = "";
        TileInteraction tileAction;
        Entity nearby;
        public CharAnim sprite;
        float shotT = 9f;           // seconds since the last shot (drives the gun's action)
        float actT;                 // a short tool, interact or use animation is playing
        string actItem = "";
        bool sprinting;
        float lightEnergy, flashEnergy;
        // named weapons
        public float gunArt, meleeArt;          // Weapon Art charge for the gun in hand and the melee weapon
        float spinT;                            // how long the trigger has been held (Yardmaster)
        int shotCount;                          // shots fired with the gun in hand (Keystone, Old Thunder)
        public float blackoutT;                 // Blackout's dark after each shot
        public float rootT;                     // planted for a moment (the Mana Blast's wind-up)
        readonly List<KeyValuePair<float, Bullets.Shot>> echoes = new List<KeyValuePair<float, Bullets.Shot>>();

        public Player()
        {
            steps = true;
        }

        public override void Start()
        {
            S = g.P;
            g.Local = this;
            g.Abilities.ResetForMap();
            sprite = new CharAnim(g.Art);
            body = Collider.Circle(pos.x, pos.y - 4, Radius, Collider.PlayerLayer, this);
            map.physics.AddDynamic(body);
        }

        /// The point the player aims and shoots from, on the ground plane.
        public Vec2 Center() => pos + new Vec2(0, -4);

        public void Teleport(Vec2 p)
        {
            pos = p;
            body.x = p.x;
            body.y = p.y - 4;
        }

        // ------------------------------------------------------------ hotbar

        /// Fixed slots: 1 and 2 are guns, 3 hoe, 4 watering can, 5 seeds (home only).
        public List<HotSlot> Hotbar()
        {
            var hb = new List<HotSlot>();
            for (int s = 0; s < 2; s++)
                hb.Add(new HotSlot { kind = S.Gun(s) != null ? "gun" : "empty", slot = s });
            if (!g.InRegion)
            {
                hb.Add(new HotSlot { kind = "tool", id = "hoe" });
                hb.Add(new HotSlot { kind = "tool", id = "can" });
                hb.Add(new HotSlot { kind = "seed" });
            }
            return hb;
        }

        public HotSlot Active()
        {
            var hb = Hotbar();
            S.active = Mth.Clamp(S.active, 0, hb.Count - 1);
            if (hb[S.active].kind == "empty") S.active = 0;
            return hb[S.active];
        }

        public GunInst CurrentGun()
        {
            var a = Active();
            return a.kind == "gun" ? S.Gun(a.slot) : null;
        }

        public List<string> OwnedSeeds()
        {
            var o = new List<string>();
            foreach (var kv in S.inv)
                if (g.Data.Item(kv.Key).type == "seed" && kv.Value > 0) o.Add(kv.Key);
            o.Sort(string.CompareOrdinal);
            return o;
        }

        void CycleSeed()
        {
            var seeds = OwnedSeeds();
            if (seeds.Count == 0) return;
            int i = seeds.IndexOf(S.seedSel);
            S.seedSel = seeds[(i + 1) % seeds.Count];
        }

        void Select(int i)
        {
            if (buildMode)
            {
                if (i < g.Data.buildOrder.Count)
                {
                    buildSel = i;
                    g.Sfx("ui");
                }
                return;
            }
            var hb = Hotbar();
            if (i < 0 || i >= hb.Count || hb[i].kind == "empty") return;
            if (S.active == i && hb[i].kind == "seed") CycleSeed();
            S.active = i;
            CancelReload();
            g.Sfx("ui");
        }

        void SlotInput()
        {
            for (int i = 0; i < 7; i++)
                if (input.Pressed(Act.Slot1 + i))
                {
                    Select(i);
                    return;
                }
            if (input.Pressed(Act.Swap))
            {
                // Swap flips between the two guns.
                if (!buildMode)
                {
                    S.active = (S.active == 0 && S.Gun(1) != null) ? 1 : 0;
                    CancelReload();
                    g.Sfx("ui");
                }
                return;
            }
            int n = 0;
            if (input.Pressed(Act.SlotNext)) n = 1;
            else if (input.Pressed(Act.SlotPrev)) n = -1;
            if (n == 0) return;
            if (buildMode)
            {
                int c = g.Data.buildOrder.Count;
                buildSel = (buildSel + n + c) % c;
            }
            else
            {
                var hb = Hotbar();
                int idx = S.active;
                for (int step = 0; step < hb.Count; step++)
                {
                    idx = (idx + n + hb.Count) % hb.Count;
                    if (hb[idx].kind != "empty") break;
                }
                S.active = idx;
                CancelReload();
            }
            g.Sfx("ui");
        }

        // ------------------------------------------------------------ frame

        public override void Step(float dt)
        {
            if (dead)
            {
                sprite.Step(dt);
                return;
            }
            SlotInput();
            if (S.active != lastActive)
            {
                // the gun in hand brings its own properties
                lastActive = S.active;
                gunArt = 0f;
                shotCount = 0;
                g.Changed();
            }
            var st = S.St;
            var ab = g.Abilities;
            ab.Step(dt, this);
            g.Powers.Input(this);
            fireCd = Math.Max(0f, fireCd - dt);
            rollCd = Math.Max(0f, rollCd - dt);
            // rolls held in reserve come back one at a time
            int maxRolls = st.RollCharges;
            if (rolls > maxRolls) rolls = maxRolls;
            if (rolls < maxRolls)
            {
                rollRefill -= dt;
                if (rollRefill <= 0f)
                {
                    rolls++;
                    rollRefill = 0.55f * st.RollCooldownMult;
                }
            }
            invuln = Math.Max(0f, invuln - dt);
            hurtFlash = Math.Max(0f, hurtFlash - dt);
            cleanBonusT = Math.Max(0f, cleanBonusT - dt);
            comboWindow = Math.Max(0f, comboWindow - dt);
            actT = Math.Max(0f, actT - dt);
            shotT += dt;
            blackoutT = Math.Max(0f, blackoutT - dt);
            rootT = Math.Max(0f, rootT - dt);
            boonHasteT = Math.Max(0f, boonHasteT - dt);
            if (shotT > 0.35f) spinT = 0f;
            StepEchoes(dt);
            shake = Math.Max(0f, shake - dt * 14f);
            if (comboWindow <= 0f && swingT <= 0f) combo = 0;

            Vec2 move = input.move;
            if (move.Length() > 1f) move = move.Normalized();

            // aim
            if (input.usingGamepad)
            {
                // the right stick past its dead zone, else the walk; then aim assist (Player.Aim.cs)
                float dz = g.Settings != null ? g.Settings.stickDeadzone : 0.35f;
                if (input.aimStick.Length() > dz) aim = AssistedAim(input.aimStick.Normalized(), dt);
                else if (move.Length() > 0.2f) aim = AssistedAim(move.Normalized(), dt);
            }
            else
            {
                assistTarget = null;
                assistBend = 0f;
                Vec2 m = input.mouseWorld - (Center() + new Vec2(0, -ShotHeight));
                if (m.Length() > 3f) aim = m.Normalized();
            }

            // movement
            sprinting = false;
            int mask = Collider.Solid | Collider.Enemy;
            if (rollT > 0f)
            {
                rollT -= dt;
                velocity = rollDir * 250f * (map is Floor lg && lg.mods.Has("low_gravity") ? 1.3f : 1f);
                mask = Collider.Solid;
            }
            else
            {
                float speed = 82f * st.MoveMult * (ab.berserkT > 0f ? 1.25f : 1f) * (ab.slipT > 0f ? 1.2f : 1f);
                // Sprint held, or (in the settings) pressed once to toggle
                if (g.Settings.sprintToggle && input.Pressed(Act.Sprint)) sprintOn = !sprintOn;
                bool wantSprint = g.Settings.sprintToggle ? sprintOn : input.Held(Act.Sprint);
                if (wantSprint && stamina > 1f && move.Length() > 0.1f)
                {
                    speed *= 1.45f;
                    stamina -= 14f * dt;
                    stamDelay = 0.6f;
                    sprinting = true;
                }
                if (!g.Powers.Hovering) speed *= map.SlowFactor(pos);
                if (boonHasteT > 0f) speed *= 1f + Boons.Sum(g, "kill_haste");
                if (rootT > 0f) speed = 0f;
                if (swingT > 0f || actT > 0f || chargeT >= ChargeStart) speed *= 0.55f;
                velocity = move * speed + knock;
                if (input.Pressed(Act.Dodge) && rollCd <= 0f && rolls > 0 && stamina >= 25f * st.RollCostMult)
                {
                    StartRoll(move);
                    mask = Collider.Solid;
                }
            }
            knock = knock.Lerp(Vec2.Zero, Math.Min(1f, 12f * dt));
            if (drift.x != 0f || drift.y != 0f)
            {
                velocity += drift * (rollT > 0f ? 0.25f : 1f);
                drift = Vec2.Zero;
            }
            Vec2 c = map.physics.Move(Center(), Radius, velocity * dt, mask, body, out _);
            pos = c + new Vec2(0, 4);
            body.x = c.x;
            body.y = c.y;
            StepTechniques(dt);

            stamDelay -= dt;
            if (stamDelay <= 0f) stamina = Math.Min(100f, stamina + 24f * dt);

            // melee swing in progress
            if (swingT > 0f)
            {
                swingT -= dt;
                if (!swingHitDone && swingT <= swingTotal * 0.6f)
                {
                    swingHitDone = true;
                    MeleeHit();
                }
            }

            // reload in progress
            if (reloading)
            {
                reloadT += dt;
                if (reloadT >= reloadTotal) FinishReload(false);
            }

            UpdateInteraction();
            Actions();
            Animate(dt);
        }

        Vec2 knock;
        int rolls = 1, lastActive = -1;
        float rollRefill;
        /// Something carrying the player along this tick (wind, suction, a
        /// current), in units per second. Whatever sets it sets it every
        /// tick; it is cleared once used. A roll shrugs most of it off.
        public Vec2 drift;

        public void StartRoll(Vec2 move)
        {
            rollDir = move.Length() > 0.2f ? move.Normalized() : aim;
            rollT = 0.3f;
            BeginRollTechniques();
            // one roll in hand: the old pause between rolls. More in reserve: they chain, and refill one at a time.
            var st = S.St;
            rolls = Math.Max(0, rolls - 1);
            rollCd = 0.32f;
            rollRefill = 0.55f * st.RollCooldownMult;
            invuln = Math.Max(invuln, 0.32f);
            stamina -= 25f * st.RollCostMult;
            g.Abilities.OnRoll(this);
            stamDelay = 0.7f;
            actT = 0f;
            CancelReload();
            g.Sfx("roll");
        }

        void Actions()
        {
            if (input.Pressed(Act.Build) && !g.InRegion)
            {
                buildMode = !buildMode;
                CancelReload();
                g.Sfx("ui");
                g.Toast(buildMode ? "Build mode: keys 1 to 7 choose a piece, left click places, right click removes." : "Build mode off.");
            }
            if (input.Pressed(Act.Interact) && (tileAction != null || nearby != null))
            {
                DoAct("interact", 0.3f);
                if (tileAction != null) tileAction.action();
                else nearby.Interact(this);
                return;
            }
            if (input.Pressed(Act.Heal))
            {
                if (S.QuickHeal()) DoAct("use", 0.42f);
            }
            if (input.Pressed(Act.Anchor) && g.InRegion) map.PlaceAnchor(this);
            if (rollT > 0f) return;

            if (buildMode)
            {
                if (input.Pressed(Act.Fire))
                {
                    DoAct("interact", 0.2f);
                    map.PlaceBuilding(g.Data.buildOrder[buildSel], TargetTile());
                }
                else if (input.Pressed(Act.Melee)) map.RemoveBuilding(TargetTile());
                return;
            }

            if (input.Pressed(Act.Melee) && swingT <= 0f)
            {
                StartSwing();
                return;
            }

            var a = Active();
            switch (a.kind)
            {
                case "gun":
                    if (input.Pressed(Act.Reload)) PressReload();
                    TryFire();
                    break;
                case "tool":
                    if (input.Pressed(Act.Fire) && (actT <= 0f || actItem == ""))
                    {
                        if (a.id == "hoe") DoAct("melee", 0.24f, "hoe");
                        else DoAct("water", 0.42f, "can");
                        map.UseTool(a.id, TargetTile());
                    }
                    break;
                case "seed":
                    if (input.Held(Act.Fire))
                    {
                        if (input.Pressed(Act.Fire)) DoAct("interact", 0.3f);
                        map.UseTool("seed", TargetTile());
                    }
                    break;
            }
        }

        /// A short action animation that is not a fight move.
        public void DoAct(string anim, float time, string item = "")
        {
            actT = time;
            actItem = item;
            sprite.Play(anim, true);
            sprite.speedScale = sprite.Loops(anim) ? 1f : sprite.Length(anim) / time;
        }

        /// The tile the player is pointing at, kept within arm's reach.
        public Vec2i TargetTile()
        {
            Vec2 target;
            if (input.usingGamepad) target = pos + new Vec2(0, -4) + aim * 17f;
            else
            {
                target = input.mouseWorld;
                Vec2 d = target - pos;
                if (d.Length() > MapBase.T * 2.4f) target = pos + d.Normalized() * MapBase.T * 2.4f;
            }
            return new Vec2i(Mth.FloorToInt(target.x / MapBase.T), Mth.FloorToInt(target.y / MapBase.T));
        }

        // ------------------------------------------------------------ guns

        /// Where the muzzle is on screen right now.
        Vec2 MuzzlePoint()
        {
            var inst = CurrentGun();
            if (inst == null) return Center() + new Vec2(0, -ShotHeight) + aim * 10f;
            var d = g.Art.GunFor(g.Data, inst.id);
            return pos + sprite.Hand() + aim * (d.muzzleX - d.pivotX);
        }

        void TryFire()
        {
            var inst = CurrentGun();
            if (inst == null) return;
            var def = g.Data.weapons[inst.id];
            bool want = def.auto ? input.Held(Act.Fire) : input.Pressed(Act.Fire);
            if (!want || reloading || fireCd > 0f || swingT > 0f) return;
            if (inst.mag <= 0)
            {
                if (input.Pressed(Act.Fire)) g.Sfx("empty");
                StartReload();
                return;
            }
            inst.mag--;
            var st = S.St;
            var ab = g.Abilities;
            shotCount++;
            float rateBonus = 1f;
            if (def.unique == "spinup")
            {
                // the Yardmaster winds up the longer the trigger is held
                spinT += 1f / Math.Max(0.5f, def.fireRate);
                rateBonus = 1f + 0.6f * Mth.Clamp(spinT / 2f, 0f, 1f);
            }
            fireCd = 1f / (def.fireRate * st.FireRateMult * (1f + ab.SlipFire) * rateBonus);
            // the gun's own damage; what the player adds is worked out when the shot lands (Combat)
            float dmg = S.GunDamage(inst);
            if (cleanBonusT > 0f) dmg *= 1.25f;
            float spread = Mth.DegToRad(S.GunSpread(inst));
            float range = S.GunRange(inst) * (map is Floor lgf && lgf.mods.Has("low_gravity") ? 1.25f : 1f);
            Vec2 muzzle = Center() + aim * 9f;
            var col = cleanBonusT <= 0f ? Rgba.Hex("f7d16d") : Rgba.Hex("f08a2a");
            bool opening = ab.TakeOpeningShot();
            float proc = 1f / MathF.Sqrt(Math.Max(1, def.pellets));
            // what a named weapon does to the shot as it leaves
            float shotMult = 0f;
            int extraPierce = def.pierce;
            bool blast = false;
            float radius = 1.5f;
            switch (def.unique)
            {
                case "last_word":
                    if (inst.mag == 0) { shotMult = 3f; extraPierce += 3; col = Rgba.Hex("ff4a6a"); radius = 2.5f; }
                    break;
                case "keystone":
                    if (shotCount % 5 == 0) { shotMult = 2.5f; extraPierce += 5; col = Rgba.Hex("4fc7b4"); radius = 3f; }
                    break;
                case "thunder":
                    if (shotCount % 25 == 0) { shotMult = 2f; blast = true; col = Rgba.Hex("f08a2a"); radius = 3f; }
                    break;
                case "blackout":
                    blackoutT = 0.35f;
                    col = Rgba.Hex("7d4fa0");
                    break;
                case "dawn":
                case "first_light":
                    col = Rgba.Hex("fff0b0");
                    radius = 2f;
                    break;
            }
            // Echo Chamber: now and then the whole shot goes off twice
            int volleys = g.Rnd.Float() < st[Stat.Echo] ? 2 : 1;
            for (int v = 0; v < volleys; v++)
                for (int i = 0; i < def.pellets; i++)
                {
                    Vec2 dir = aim.Rotated(g.Rnd.Range(-spread, spread) + (v > 0 ? g.Rnd.Range(-0.05f, 0.05f) : 0f));
                    var shot = new Bullets.Shot
                    {
                        pos = muzzle, vel = dir * def.projectileSpeed * g.Rnd.Range(0.93f, 1.05f), dmg = dmg, left = range, fromPlayer = true,
                        color = v > 0 ? Rgba.Hex("4fc7b4") : col, brk = def.brk, knock = def.knock, radius = radius,
                        gun = true, crit = opening, pierce = st.Pierce + extraPierce, proc = proc, wid = def.id, mult = shotMult, blast = blast,
                    };
                    map.bullets.Fire(shot);
                    // Afterimage: the same shot again, a moment later
                    if (def.unique == "echo") echoes.Add(new KeyValuePair<float, Bullets.Shot>(0.22f, shot));
                    // First Light: a twin shot from beside you
                    if (def.unique == "first_light")
                    {
                        var twin = shot;
                        twin.pos = muzzle + aim.Orthogonal() * 6f;
                        twin.mult = 0.6f;
                        map.bullets.Fire(twin);
                    }
                }
            bool big = def.pellets > 1;
            sprite.Face(aim);
            map.AddFx(big ? "flash_l" : "flash_s", MuzzlePoint(), aim.Angle(), 30f);
            flashEnergy = big ? 1.1f : 0.8f;
            shotT = 0f;
            actT = 0f;
            if (velocity.Length() <= 8f)
            {
                sprite.speedScale = 1f;
                sprite.Play("shoot", true);
            }
            shake = Math.Max(shake, big ? 2.5f : 1f);
            g.Sfx(def.sound);
            g.Changed();
        }

        int Reserve(WeaponDef def) => def.ammo == "" ? 9999 : S.Count(def.ammo);

        public void StartReload()
        {
            var inst = CurrentGun();
            if (inst == null || reloading) return;
            var def = g.Data.weapons[inst.id];
            if (inst.mag >= S.MagCap(inst)) return;
            if (Reserve(def) <= 0)
            {
                if (input.Pressed(Act.Fire) || input.Pressed(Act.Reload))
                    g.Toast("Out of " + g.Data.NameOf(def.ammo) + ". Craft more at the workbench or buy from Dee.");
                return;
            }
            reloading = true;
            reloadT = 0f;
            reloadTotal = def.reloadTime * S.St.ReloadTimeMult;
            reloadTried = false;
            g.Sfx("reload");
        }

        /// Second press during a reload: inside the bright window it is a
        /// clean reload (instant, bonus damage); outside it the weapon jams.
        void PressReload()
        {
            if (!reloading)
            {
                StartReload();
                return;
            }
            if (reloadTried) return;
            reloadTried = true;
            var def = g.Data.weapons[CurrentGun().id];
            float frac = reloadT / reloadTotal;
            if (frac >= def.cleanFrom && frac <= def.cleanTo) FinishReload(true);
            else
            {
                reloadTotal += 0.5f;
                g.Sfx("jam");
                map.bullets.Text(pos + new Vec2(0, -44), "jammed", Rgba.Hex("d37853"));
            }
        }

        void FinishReload(bool clean)
        {
            var inst = CurrentGun();
            reloading = false;
            if (inst == null) return;
            var def = g.Data.weapons[inst.id];
            int need = S.MagCap(inst) - inst.mag;
            int take = need;
            if (def.ammo != "")
            {
                take = Math.Min(need, S.Count(def.ammo));
                S.RemoveItem(def.ammo, take);
            }
            inst.mag += take;
            g.Abilities.OnReloaded();
            if (clean && def.HasArt && gunArt >= def.artCost)
            {
                gunArt = 0f;
                WeaponUniques.Unleash(g, map, this, def, S.GunDamage(inst) * 6f);
            }
            if (clean)
            {
                cleanBonusT = 4f;
                g.Sfx("clean");
                map.bullets.Text(pos + new Vec2(0, -44), "clean reload", Rgba.Hex("f7d16d"));
            }
            else g.Sfx("reload", 1.2f);
            g.Changed();
        }

        void CancelReload()
        {
            reloading = false;
            reloadT = 0f;
        }

        /// Damage dealt with a weapon that has a Weapon Art fills its charge.
        public void ChargeArt(WeaponDef w, float dealt)
        {
            if (w.IsMelee)
            {
                bool was = meleeArt >= w.artCost;
                meleeArt = Math.Min(w.artCost, meleeArt + dealt);
                if (!was && meleeArt >= w.artCost) { g.Toast(w.artName + " is ready: land the third blow of a combo."); g.Sfx("clean", 1.4f); }
            }
            else
            {
                bool was = gunArt >= w.artCost;
                gunArt = Math.Min(w.artCost, gunArt + dealt);
                if (!was && gunArt >= w.artCost) { g.Toast(w.artName + " is ready: make a clean reload."); g.Sfx("clean", 1.4f); }
            }
        }

        void StepEchoes(float dt)
        {
            for (int i = echoes.Count - 1; i >= 0; i--)
            {
                float t = echoes[i].Key - dt;
                if (t > 0f)
                {
                    echoes[i] = new KeyValuePair<float, Bullets.Shot>(t, echoes[i].Value);
                    continue;
                }
                var s = echoes[i].Value;
                s.pos = Center() + s.vel.Normalized() * 9f;
                s.color = Rgba.Hex("4fc7b4");
                s.mult = 0.7f;
                map.bullets.Fire(s);
                echoes.RemoveAt(i);
            }
        }

        // ------------------------------------------------------------ melee

        public void StartSwing()
        {
            var def = g.Data.weapons[S.melee];
            combo = comboWindow > 0f ? (combo + 1) % 3 : 0;
            swingTotal = def.swingTime * (combo == 2 ? 1.25f : 1f) * S.St.SwingTimeMult;
            swingT = swingTotal;
            swingHitDone = false;
            OnSwingStarted();
            comboWindow = swingTotal + 0.45f;
            actT = 0f;
            CancelReload();
            sprite.Face(aim);
            string anim = combo == 2 ? "heavy" : "melee";
            sprite.Play(anim, true);
            sprite.speedScale = sprite.Length(anim) / swingTotal;
            var sw = map.AddFx("swoosh", Center() + new Vec2(0, -ShotHeight) + aim * 4f, aim.Angle(), 4f / swingTotal);
            sw.flipY = combo % 2 == 1;
            if (combo == 2) sw.scale = 1.2f;
            g.Sfx("swing", 1f + 0.12f * combo);
        }

        void MeleeHit()
        {
            var def = g.Data.weapons[S.melee];
            var st = S.St;
            float mult = (combo == 2 ? 1.6f * (1f + st[Stat.HeavyDamage]) : 1f) * (1f + combo * st[Stat.ComboDamage]) * SwingBonus;
            float weapon = S.Melee != null ? S.MeleeDamage(S.Melee) : def.damage;
            Vec2 origin = Center();
            string u = def.unique;
            float halfArc = Mth.DegToRad(def.arc) * 0.5f * (1f + 0.5f * swingCharge);
            bool hitAny = false;
            float landed = 0f;
            var targets = map.entities;
            int count = targets.Count;
            for (int i = 0; i < count; i++)
            {
                var n = targets[i];
                if (n.removed || !n.hittable) continue;
                Vec2 to = n.pos + new Vec2(0, -4) - origin;
                float r = n.hitRadius;
                float d = to.Length();
                if (d > def.reach + r) continue;
                if (d > r + 5f && Math.Abs(aim.AngleTo(to)) > halfArc) continue;
                hitAny = true;
                var info = new HitInfo
                {
                    melee = true, hasDir = true, dir = aim, brk = def.brk * mult * (u == "thirteen" ? 2f : 1f), hasBrk = true, knock = def.knock * mult, hasKnock = true,
                    gather = S.GatherPower(), slow = combo == 2 && def.unique == "furrow", team = "player", guardBreak = swingCharge > 0f,
                };
                // things that fight back go through Combat (crits, bleeding, life steal); a tree is just hit
                if (n is IFoe)
                {
                    landed = Math.Max(landed, g.Combat.Strike(map, n, weapon * mult, info, true, 0f, swingCounter, false, false, 1f, def.id));
                    // Second Opinion: now and then the graft strikes again
                    if (u == "graft" && !n.removed && g.Rnd.Chance(0.25f)) g.Combat.Strike(map, n, weapon * mult * 0.6f, info, true, 0f, false, false, false, 1f, def.id);
                    // the Lash and the Crook draw things in
                    if ((u == "lash" || (u == "crook" && combo == 2)) && n is Enemy pulled && !pulled.removed) pulled.Shove((origin - pulled.pos).Normalized() * (u == "lash" ? 160f : 120f));
                }
                else n.TakeDamage(weapon * mult, info);
            }
            // Vespers: the third blow rings out and staggers everything near
            if (combo == 2 && u == "toll")
            {
                var toll = map.zones.Wave(pos, 6f, 140f, 0.45f, weapon * 0.5f * st.MeleeMult, Rgba.Hex("e4cd79"));
                toll.hitsPlayer = false;
                toll.hitsEnemies = true;
                toll.tag = "player";
                foreach (var e in map.entities)
                    if (e is Enemy en && !en.removed && en.pos.DistanceSqTo(pos) < 70f * 70f) en.Stun(0.8f);
                g.Sfx("gate", 0.6f);
            }
            if (combo == 2 && def.HasArt && meleeArt >= def.artCost)
            {
                meleeArt = 0f;
                WeaponUniques.Unleash(g, map, this, def, weapon * 4f * st.MeleeMult);
            }
            if (hitAny) shake = Math.Max(shake, combo == 2 ? 2.5f : 1.2f);
            if (landed > 0f) OnMeleeLanded(weapon);
            // Earthbreaker: the third hit of a combo breaks the ground ahead
            int eb = S.AbilityLevel("earthbreaker");
            if (combo == 2 && eb > 0)
            {
                float dmg = weapon * mult * st.MeleeMult * g.Data.abilities["earthbreaker"].A(eb);
                Vec2 at = pos + aim * (def.reach + 14f);
                map.zones.Add(new Zone
                {
                    shape = ZoneShape.Circle, pos = at, radius = 30f * (1f + st[Stat.BlastRadius]), warn = 0f, live = 0.18f, damage = dmg,
                    hitsPlayer = false, hitsEnemies = true, color = Rgba.Hex("d9b45a"), knock = 70f, tag = "player",
                });
                map.bullets.SparkAt(at, Rgba.Hex("d9b45a"), 16);
                shake = Math.Max(shake, 3.5f);
                g.Sfx("break", 0.8f, -4f);
            }
        }

        // ------------------------------------------------------------ damage

        public override void TakeDamage(float amount, HitInfo info)
        {
            if (dead) return;
            if (invuln > 0f && !info.dot) return;
            var st = S.St;
            var ab = g.Abilities;
            float dmg;
            if (info.dot) dmg = amount * st.DamageTakenMult;
            else
            {
                if (g.Rnd.Float() < st.Dodge)
                {
                    map.bullets.Text(pos + new Vec2(0, -44), "dodged", Rgba.Hex("9fd6e8"));
                    invuln = 0.25f;
                    return;
                }
                dmg = Math.Max(1f, amount * 100f / (100f + S.Defense() * 6f)) * st.DamageTakenMult;
                if (ab.berserkT > 0f) dmg *= 1.2f;
                // thorns: what struck up close is struck back
                if (info.melee && info.attacker != null && !info.attacker.removed && st[Stat.Thorns] > 0f)
                {
                    var foe = info.attacker;
                    float thorns = st[Stat.Thorns];
                    map.Defer(() =>
                    {
                        if (foe.removed || !foe.hittable) return;
                        foe.TakeDamage(thorns, new HitInfo { team = "player" });
                        map.statuses.Apply(foe, StatusKind.Bleed, thorns * (1f + st[Stat.StatusDamage]));
                    });
                }
                dmg = ab.Absorb(dmg);
            }
            if (dmg > 0f) S.hp -= dmg;
            g.Changed();
            if (!info.dot)
            {
                if (dmg > 0f) g.Rumble(0.35f, 0.55f, 0.18f);
                invuln = 0.45f;
                hurtFlash = dmg > 0f ? 0.2f : 0.08f;
                shake = dmg > 0f ? 4f : 2f;
                g.Sfx(dmg > 0f ? "hurt" : "hit", 1f, dmg > 0f ? 0f : -6f);
                if (info.hasDir) knock += info.dir * 100f;
            }
            if (S.hp <= 0f && ab.OnLethal(this)) return;
            // Second Breath: once a floor, a killing blow leaves 1 health
            if (S.hp <= 0f && g.Run != null && !g.Run.spared && Boons.Sum(g, "cheat_death") > 0f)
            {
                g.Run.spared = true;
                S.hp = 1f;
                invuln = 1.5f;
                map.bullets.Text(pos + new Vec2(0, -46), "SECOND BREATH", Rgba.Hex("f4b14b"));
                g.Sfx("levelup", 0.5f);
                return;
            }
            if (S.hp <= 0f)
            {
                S.hp = 0f;
                dead = true;
                velocity = Vec2.Zero;
                sprite.HoldNothing();
                sprite.speedScale = 1f;
                sprite.flash = 0f;
                sprite.alpha = 1f;
                sprite.Play("death", true);
                camShake = Vec2.Zero;
                g.OnPlayerDied(this);
            }
        }

        // ------------------------------------------------------------ interaction

        void UpdateInteraction()
        {
            tileAction = null;
            nearby = null;
            prompt = "";
            float bestD = 9999f;
            var list = map.entities;
            for (int i = 0; i < list.Count; i++)
            {
                var n = list[i];
                if (n.removed || !n.interactable || !n.CanInteract()) continue;
                float d = n.pos.DistanceTo(pos);
                if (d < n.interactRadius && d < bestD)
                {
                    nearby = n;
                    bestD = d;
                }
            }
            tileAction = map.TileInteractionFor(this);
            if (tileAction != null) prompt = tileAction.prompt;
            else if (nearby != null) prompt = nearby.Prompt();
        }

        // ------------------------------------------------------------ presentation

        /// Chooses the body animation, puts the right thing in the hand and
        /// runs the small effects. This is the only place gameplay state
        /// becomes visuals.
        void Animate(float dt)
        {
            sprite.look = S.appearance;
            sprite.armor = S.armor;
            var a = Active();
            bool armed = a.kind == "gun" && !buildMode;
            bool moving = velocity.Length() > 8f;
            bool oneShot = false;

            if (rollT > 0f)
            {
                sprite.Face(rollDir);
                sprite.speedScale = 1f;
                sprite.Play("roll");
                oneShot = true;
            }
            else if (swingT > 0f) oneShot = true;
            else if (hurtFlash > 0.12f && actT <= 0f)
            {
                sprite.speedScale = 1f;
                sprite.Play("hit");
                oneShot = true;
            }
            else if (actT > 0f) oneShot = true;
            else if (reloading && !moving)
            {
                sprite.Face(aim);
                sprite.Play("reload");
                sprite.speedScale = sprite.Length("reload") / Math.Max(0.2f, reloadTotal);
                oneShot = true;
            }
            else if (armed && shotT < 0.14f && !moving)
            {
                sprite.Face(aim);
                sprite.speedScale = 1f;
                if (sprite.anim != "shoot") sprite.Play("shoot");
                oneShot = true;
            }

            if (!oneShot)
            {
                sprite.speedScale = 1f;
                if (armed || !moving || actT > 0f) sprite.Face(aim);
                else sprite.Face(velocity);
                string b = moving ? (sprinting ? "run" : "walk") : "idle";
                sprite.Play(b + (armed ? "_gun" : ""));
            }
            sprite.Step(dt);
            Hold(a, armed);

            // flashes and lights
            if (hurtFlash > 0f)
            {
                sprite.flash = g.Settings.reduceFlashing ? 0.3f : 0.7f;
                sprite.flashColor = Rgba.Hex("e6ab7e");
            }
            else sprite.flash = 0f;
            sprite.alpha = (invuln > 0f && rollT <= 0f && (int)(invuln * 20f) % 2 == 0) ? 0.55f : 1f;
            float dark = map.Darkness();
            if (g.InRegion) dark = Math.Max(dark, 0.25f);
            lightEnergy = Mth.Lerp(lightEnergy, 0.7f * dark, Math.Min(1f, 3f * dt));
            flashEnergy = Math.Max(0f, flashEnergy - dt * 12f);
            float sk = shake * g.Settings.shake;
            camShake = new Vec2(MathF.Round(g.Rnd.Range(-1f, 1f) * sk), MathF.Round(g.Rnd.Range(-1f, 1f) * sk));
        }

        void HoldArt(string id, int frame, float kick, float angle, bool behind)
        {
            var art = g.Art;
            if (art.melee.TryGetValue(id, out var m)) sprite.HoldWeapon(m.row, 0, m.pivotX, m.pivotY, angle, behind);
            else
            {
                var gun = art.GunFor(g.Data, id);
                sprite.HoldWeapon(gun.row, frame, gun.pivotX + kick, gun.pivotY, angle, behind);
            }
        }

        void Hold(HotSlot a, bool armed)
        {
            if (rollT > 0f || dead)
            {
                sprite.HoldNothing();
                return;
            }
            bool behind = sprite.dir == 2;
            float side = aim.x >= 0f ? 1f : -1f;
            if (swingT > 0f)
            {
                var def = g.Data.weapons[S.melee];
                float prog = 1f - swingT / swingTotal;
                float half = Mth.DegToRad(def.arc) * 0.5f;
                float dirSign = combo % 2 == 0 ? 1f : -1f;
                float ang = aim.Angle() + Mth.Lerp(-half, half, Mth.Clamp(prog * 1.3f, 0f, 1f)) * dirSign;
                HoldArt(S.melee, 0, 0, ang, behind);
                return;
            }
            if (actT > 0f && actItem != "")
            {
                float p = 1f - actT / 0.3f;
                float ang = aim.Angle() + (actItem == "hoe" ? Mth.Lerp(-1.1f, 0.5f, Mth.Clamp(p, 0f, 1f)) : 0.35f) * side;
                HoldArt(actItem, 0, 0, ang, behind);
                return;
            }
            if (actT > 0f || buildMode)
            {
                sprite.HoldNothing();
                return;
            }
            if (armed)
            {
                var inst = S.Gun(a.slot);
                string cls = g.Data.weapons[inst.id].cls;
                int f = 0;
                if (reloading)
                {
                    float fr = reloadT / Math.Max(0.01f, reloadTotal);
                    f = fr < 0.35f ? 3 : (fr < 0.7f ? 4 : 5);
                }
                else if (cls == "shotgun")
                {
                    // fire, then rack the pump
                    if (shotT < 0.07f) f = 1;
                    else if (shotT > 0.16f && shotT < 0.30f) f = 2;
                    else if (shotT >= 0.30f && shotT < 0.40f) f = 3;
                }
                else
                {
                    if (shotT < 0.05f) f = 1;
                    else if (shotT < 0.10f) f = 2;
                }
                float kick = shotT < 0.05f ? 2f : (shotT < 0.09f ? 1f : 0f);
                float ang = aim.Angle();
                if (reloading) ang += 0.5f * side;
                HoldArt(inst.id, f, kick, ang, behind);
                return;
            }
            if (a.kind == "tool")
            {
                float rest = a.id == "hoe" ? 0.9f : 0.2f;
                HoldArt(a.id, 0, 0, aim.x >= 0f ? -rest : Mth.Pi + rest, behind);
                return;
            }
            sprite.HoldNothing();
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            sprite.look = S.appearance;
            sprite.armor = S.armor;
            sprite.Draw(r, pos);
            // a lantern for the night and a brief flash for every shot
            f.Light(pos + new Vec2(0, -14), new Rgba(1f, 0.86f, 0.62f), 84f, lightEnergy);
            f.Light(pos + new Vec2(0, -14), new Rgba(1f, 0.8f, 0.45f), 56f, flashEnergy);
            if (dead) return;
            g.Abilities.Draw(f, this);

            // small things drawn over the player
            r.layer = Layers.PlayerFx;
            r.key = 0;
            Vec2 p = pos.Round();
            if (reloading)
            {
                var inst = CurrentGun();
                if (inst != null)
                {
                    var def = g.Data.weapons[inst.id];
                    float w = 26f, x = p.x - 13f, y = p.y - 46f;
                    r.Box("bar_thin", new RectF(x - 1, y - 1, w + 2, 6));
                    r.Rect(x, y, w, 4, Rgba.Hex("2b2733"));
                    float wx = MathF.Round(x + w * def.cleanFrom);
                    float ww = MathF.Round(w * (def.cleanTo - def.cleanFrom));
                    r.Rect(wx, y, ww, 4, Rgba.Hex("efd886"));
                    r.Rect(wx, y + 3, ww, 1, Rgba.Hex("d6a53a"));
                    float px = MathF.Round(x + w * Mth.Clamp(reloadT / reloadTotal, 0f, 1f));
                    r.Rect(px - 1, y - 2, 3, 8, Rgba.Hex("17111b"));
                    r.Rect(px, y - 1, 1, 6, Rgba.Hex("fbf9f2"));
                }
            }
            if (cleanBonusT > 0f)
            {
                bool blink = cleanBonusT > 1f || (int)(cleanBonusT * 8f) % 2 == 0;
                if (blink) r.Ui("star", p.x - 3, p.y + (reloading ? -57 : -50));
            }
            if (input.usingGamepad && Active().kind == "gun" && !buildMode)
            {
                Vec2 o = p + new Vec2(0, -4 - ShotHeight);
                for (int i = 0; i < 3; i++)
                {
                    Vec2 q = (o + aim * (22f + i * 6f)).Round();
                    r.Rect(q.x, q.y, 1, 1, new Rgba(1, 1, 1, 0.7f - 0.2f * i));
                }
            }
        }
    }
}
