// Which class fights for which boss id (data/bosses.json). One line per
// boss; the class lives in its own file in this folder.
namespace Farrowgate
{
    public static class Bosses
    {
        public static BossBase Create(string id)
        {
            switch (id)
            {
                case "old_harrow": return new HarrowBoss();
                case "tallyman": return new TallymanBoss();
                case "brood_sow": return new BroodSowBoss();
                case "weathervane": return new WeathervaneBoss();
                case "grafter": return new GrafterBoss();
                case "leech": return new LeechBoss();
                case "bellringer": return new BellringerBoss();
                case "wickerwife": return new WickerwifeBoss();
                case "gantry": return new GantryBoss();
                case "captain": return new CaptainBoss();
                case "furnace_choir": return new FurnaceChoirBoss();
                case "switchback": return new SwitchbackBoss();
                case "tessel": return new TesselBoss();
                case "sporefather": return new SporefatherBoss();
                case "echo": return new EchoBoss();
                case "rootwyrm": return new RootwyrmBoss();
                case "gatewright": return new GatewrightBoss();
                case "almanacs": return new AlmanacsBoss();
                case "unsown": return new UnsownBoss();
                case "first_arch": return new FirstArchBoss();
            }
            return new StandInBoss();
        }
    }

    /// A plain fight for a boss whose own class is not written yet, so every
    /// floor can be played end to end: it keeps its distance, fires spreads
    /// and marks the ground. Drawn from the boss's sheet if it has one,
    /// otherwise as a dark shape.
    public class StandInBoss : BossBase
    {
        int volley;

        protected override void Fight(float dt, Player pl)
        {
            Vec2 to = ToPlayer(pl);
            float dist = to.Length();
            Face(to);
            stateT -= dt;
            switch (state)
            {
                case "idle":
                {
                    Vec2 want = dist > 150f ? to.Normalized() : dist < 90f ? -to.Normalized() : to.Normalized().Orthogonal();
                    Slide(want * def.speed * 0.35f * dt);
                    if (spr != null) spr.Play("walk");
                    if (stateT <= 0f)
                    {
                        volley++;
                        Go(volley % 3 == 0 ? "slam" : "aim", Wait(0.7f));
                        if (spr != null) spr.Play("attack", true);
                        if (state == "slam")
                            for (int i = 0; i < 2 + phase; i++) Blast(pl.pos + new Vec2(g.Rnd.Range(-60f, 60f), g.Rnd.Range(-60f, 60f)), 26f, 0.9f, def.damage);
                    }
                    break;
                }
                case "aim":
                    if (stateT <= 0f)
                    {
                        Fan(to.Normalized(), 3 + phase * 2, 40f + 10f * phase, 110f, def.damage * 0.4f, 320f, accent);
                        g.Sfx("shotgun", 0.7f, -4f);
                        Go("idle", Wait(1.4f));
                    }
                    break;
                default:
                    if (stateT <= 0f) Go("idle", Wait(1.6f));
                    break;
            }
        }

        public override void Draw(Frame f)
        {
            if (spr != null)
            {
                base.Draw(f);
                return;
            }
            var r = f.world;
            Vec2 p = pos.Round();
            DrawShadow(f, bodyR * 1.25f);
            var ink = flash > 0f ? Rgba.Hex("fbf9f2") : Rgba.Hex("2f2435");
            r.Disc(p.x, p.y - bodyY - 6, bodyR, bodyR * 1.2f, ink);
            r.Disc(p.x + facing.x * 6f, p.y - bodyY - 12 + facing.y * 4f, 4, 4, accent);
            DrawStun(f);
        }
    }
}
