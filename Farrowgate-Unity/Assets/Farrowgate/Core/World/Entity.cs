// The base for everything that lives on a map, and the animated character
// sprite shared by the player, NPCs and the menus.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public struct HitInfo
    {
        public bool melee, bullet, dot, slow, hasDir;
        public Vec2 dir;
        public float brk, knock, gather;
        public string team;
        public bool hasKnock, hasBrk;
        public bool crit;               // shown bigger; already included in the amount
        public float pen;               // fraction of armor this hit ignores
        public Entity attacker;         // who struck (for thorns and the like)
        public string element;          // fire, water, wind, earth, lightning, force, space, arcane; null for plain weapons
        public bool guardBreak;         // a charged blow: a shield-bearer's shield does not stop it
    }

    public abstract class Entity
    {
        public int id;
        public Vec2 pos;
        public MapBase map;
        public bool removed;
        public bool hittable, interactable, isEnemy;
        public bool steps;                  // false for things that never change on their own
        public float hitRadius = 6f;
        public float interactRadius = 24f;
        public string group = "";           // "hay", "boss_add"
        public Collider body;               // optional solid footprint

        public Game g => map.g;

        public virtual void Start() { }
        public virtual void Step(float dt) { }
        public virtual void TakeDamage(float amount, HitInfo info) { }
        public virtual bool CanInteract() => true;
        public virtual string Prompt() => "";
        public virtual void Interact(Player p) { }
        /// Add this entity's quads. The list is already set to the sorted
        /// layer with this entity's ground-point y as the key.
        public virtual void Draw(Frame f) { }
        /// A rough radius used to skip drawing things that are off screen.
        public virtual float DrawExtent => 48f;
        public virtual void OnRemoved() { }

        public void Remove()
        {
            if (removed) return;
            removed = true;
            map.MarkRemoved(this);
        }
    }

    /// A layered, animated character. Gameplay code only says what the
    /// character is doing (Play, Face); the sheet for the look comes from the
    /// baker, and this class picks the frame.
    public sealed class CharAnim
    {
        readonly ArtDb art;
        public Look look = new Look();
        public Dictionary<string, string> armor;
        public string anim = "idle";
        public int frame;
        public float t;
        public bool done;
        public int dir;                 // 0 down, 1 side, 2 up
        public bool mirror;
        public float speedScale = 1f;
        public float flash;
        public Rgba flashColor = Rgba.White;
        public float alpha = 1f;
        public Rgba tint = Rgba.White;      // multiplies the whole figure (a reflection, a shade)
        public bool showShadow = true;

        // the thing in the hand
        public bool held;
        public int heldSheet;
        public float heldSx, heldSy, heldSw, heldSh, heldPx, heldPy, heldAngle;
        public bool heldBehind;

        public CharAnim(ArtDb art) { this.art = art; }

        AnimDef Def => art.chars.anims[anim];

        /// Face along a direction. Four facings from three drawn views: the
        /// side view is mirrored for left.
        public void Face(Vec2 v)
        {
            if (Math.Abs(v.x) >= Math.Abs(v.y) * 0.85f)
            {
                dir = 1;
                mirror = v.x < 0f;
            }
            else if (v.y < 0f)
            {
                dir = 2;
                mirror = false;
            }
            else
            {
                dir = 0;
                mirror = false;
            }
        }

        public void Play(string name, bool restart = false)
        {
            if (name == anim && !restart && !done) return;
            if (!art.chars.anims.ContainsKey(name)) return;
            anim = name;
            frame = 0;
            t = 0f;
            done = false;
        }

        /// True while a one-shot animation is still running.
        public bool Busy() => !Def.loop && !done;

        /// How long an animation lasts at normal speed.
        public float Length(string name)
        {
            var a = art.chars.anims[name];
            return a.count / a.fps;
        }

        public bool Loops(string name) => art.chars.anims[name].loop;

        public void Step(float dt)
        {
            if (done) return;
            var a = Def;
            t += dt * a.fps * speedScale;
            int f = (int)t;
            if (f >= a.count)
            {
                if (a.loop)
                {
                    t = Mth.Fmod(t, a.count);
                    f = (int)t;
                }
                else
                {
                    f = a.count - 1;
                    done = true;
                }
            }
            frame = f;
        }

        public int SheetFrame() => Def.start + frame;

        /// Where the leading hand is, relative to the feet.
        public Vec2 Hand()
        {
            var c = art.chars;
            var h = c.hands[dir][SheetFrame()];
            float x = h.x - c.originX, y = h.y - c.originY;
            return new Vec2(mirror ? -x : x, y);
        }

        public void HoldNothing() { held = false; }

        /// Put a weapon or tool in the hand. `frame` and `row` pick the cell
        /// on the weapon sheet; the pivot is the grip inside that cell.
        public void HoldWeapon(int row, int frameIndex, float pivotX, float pivotY, float angle, bool behind)
        {
            held = true;
            heldSheet = art.Weapons;
            heldSx = 32 * frameIndex;
            heldSy = 16 * row;
            heldSw = 32;
            heldSh = 16;
            heldPx = pivotX;
            heldPy = pivotY;
            heldAngle = angle;
            heldBehind = behind;
        }

        void DrawHeld(RenderList r, Vec2 pos)
        {
            Vec2 h = pos + Hand();
            // keep the weapon upright when it points left
            bool flip = Math.Abs(Mth.AngleDiff(0f, heldAngle)) > Mth.Pi * 0.5f;
            r.Add(new Quad
            {
                sheet = heldSheet, sx = heldSx, sy = heldSy, sw = heldSw, sh = heldSh,
                x = h.x, y = h.y, px = heldPx, py = flip ? heldSh - heldPy : heldPy, w = heldSw, h = heldSh,
                rot = heldAngle, flipY = flip, tint = new Rgba(tint.r, tint.g, tint.b, alpha),
            });
        }

        /// Draw at a ground point. The caller has already set layer and key.
        public void Draw(RenderList r, Vec2 pos)
        {
            var c = art.chars;
            pos = pos.Round();
            if (showShadow) r.Sprite(art.Shadows, 14, 0, 18, 7, pos.x, pos.y, 9, 3);
            if (held && heldBehind) DrawHeld(r, pos);
            int sheet = art.baker.SheetFor(look, armor);
            var q = new Quad
            {
                sheet = sheet, sx = SheetFrame() * c.frameW, sy = dir * c.frameH, sw = c.frameW, sh = c.frameH,
                x = pos.x, y = pos.y, px = mirror ? c.frameW - c.originX : c.originX, py = c.originY, w = c.frameW, h = c.frameH,
                flipX = mirror, tint = new Rgba(tint.r, tint.g, tint.b, alpha),
            };
            if (flash > 0f) q.flash = new Rgba(flashColor.r, flashColor.g, flashColor.b, flash);
            r.Add(q);
            if (held && !heldBehind) DrawHeld(r, pos);
        }
    }
}
