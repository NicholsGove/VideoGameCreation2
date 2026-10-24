// Tests for controllers: Xbox, PlayStation 4 and PlayStation 5 button
// names in every prompt, the on-screen keyboard for text with a pad, menu
// lists that let the focus move on, and vibration that follows the setting
// and never runs while paused.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class ControllerTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("controllers: every prompt uses the controller's own button names (Xbox, PS4, PS5)", Names);
            Add("controllers: text can be typed with a pad on the on-screen keyboard", Keyboard);
            Add("controllers: a list hands the focus on past its first and last rows", Lists);
            Add("controllers: vibration follows the setting, the device, and never runs while paused", Vibration);
            return t;
        }

        static void Names(IFiles files)
        {
            Rig.Check(Game.PadWords("LT+A", "ps5") == "L2+Cross" && Game.PadWords("RB", "ps4") == "R1" && Game.PadWords("Start", "ps5") == "Options", "PlayStation names for the face buttons, shoulders and Options");
            Rig.Check(Game.PadWords("LT+A", "xbox") == "LT+A" && Game.PadWords("D-pad left", "ps5") == "D-pad left", "Xbox stays Xbox; the D-pad is the D-pad everywhere");
            var r = new Rig(files, 1);
            r.NewGame("Pad");
            var g = r.g;
            foreach (var kind in new[] { "xbox", "ps4", "ps5" })
            {
                r.input.usingGamepad = true;
                r.input.padKind = kind;
                r.Frames(1);
                string interact = g.Label(Act.Interact), power = g.Label(Act.Power), pause = g.Label(Act.Pause), pack = g.Label(Act.Inventory);
                if (kind == "xbox") Rig.Check(interact == "A" && power == "LT+A" && pause == "Start", "Xbox: " + interact + ", " + power + ", " + pause);
                else Rig.Check(interact == "Cross" && power == "L2+Cross" && pause == "Options" && pack == "Touchpad", kind + ": " + interact + ", " + power + ", " + pause + ", " + pack);
                g.ShowControls();
                var text = ((ControlsPanel)g.Panel).Text;
                Rig.Check(text.Contains("CONTROLLER (" + (kind == "xbox" ? "Xbox" : kind.ToUpperInvariant()) + ")"), kind + ": the Controls screen names the controller");
                Rig.Check(kind == "xbox" ? text.Contains("Interact: A") : text.Contains("Interact: Cross") && !text.Contains("Interact: A"), kind + ": and uses its buttons");
                g.ClosePanel();
                r.Frames(1);
            }
            // the keyboard still says keys
            r.input.usingGamepad = false;
            r.Frames(1);
            Rig.Check(g.Label(Act.Interact) == "E" && g.Label(Act.Pause) == "Esc", "on the keyboard, keys");
        }

        /// A small menu with one text field and one button, to drive with the pad.
        sealed class NamePanel : Panel
        {
            public string value = "";
            public bool pressed;
            public override void Build(Gui ui, int w, int h)
            {
                var c = Open(ui, w, h, 200, 40, "Name");
                ui.TextField(new RectF(c.x, c.y, 120, 14), ref value, 12);
                if (ui.Button(new RectF(c.x, c.y + 20, 60, Gui.ButtonH), "OK")) pressed = true;
            }
        }

        static void Keyboard(IFiles files)
        {
            var r = new Rig(files, 2);
            r.NewGame("Typist");
            var g = r.g;
            r.input.usingGamepad = true;
            var p = new NamePanel();
            g.OpenPanelObject(p);
            r.Frames(2);
            r.Press(Act.UiAccept);
            Rig.Check(g.Gui.KeyboardOpen, "accept on the field opens the on-screen keyboard");
            r.Press(Act.UiAccept);
            r.Press(Act.UiRight);
            r.Press(Act.UiAccept);
            Rig.Check(p.value == "AB", "letters are typed with the D-pad and accept (" + p.value + ")");
            Rig.Check(!p.pressed, "and nothing else in the menu reacts meanwhile");
            // Del, then Done on the bottom row
            r.Press(Act.UiDown);
            r.Press(Act.UiDown);
            r.Press(Act.UiDown);
            r.Press(Act.UiRight);         // from the second column: Space, then Del
            r.Press(Act.UiAccept);
            Rig.Check(p.value == "A", "Del takes one back (" + p.value + ")");
            r.Press(Act.UiRight);
            r.Press(Act.UiAccept);
            Rig.Check(!g.Gui.KeyboardOpen && g.Panel == p && p.value == "A", "Done closes the keyboard, and only the keyboard");
            // B closes it too, without closing the menu
            r.Press(Act.UiAccept);
            Rig.Check(g.Gui.KeyboardOpen, "it opens again");
            r.Press(Act.UiCancel);
            Rig.Check(!g.Gui.KeyboardOpen && g.Panel == p, "B closes the keyboard first, the menu stays");
            r.Press(Act.UiCancel);
            Rig.Check(g.Panel == null, "and a second B closes the menu");
        }

        static void Lists(IFiles files)
        {
            var r = new Rig(files, 3);
            r.NewGame("Lister");
            var g = r.g;
            r.input.usingGamepad = true;
            g.OpenPanel("inventory");
            r.Frames(2);
            Rig.Check(g.Panel is InventoryPanel, "the pack is open");
            // down through every row, and on past the last: the focus reaches a button and accept presses it
            for (int i = 0; i < 80; i++) r.Press(Act.UiDown);
            int opened = 0;
            for (int i = 0; i < 20 && g.Panel is InventoryPanel; i++)
            {
                r.Press(Act.UiDown);
                r.Press(Act.UiAccept);
                if (!(g.Panel is InventoryPanel)) opened++;
            }
            Rig.Check(opened > 0 || !(g.Panel is InventoryPanel), "past the list's last row, the pad reaches the buttons below");
        }

        static void Vibration(IFiles files)
        {
            var r = new Rig(files, 4);
            r.NewGame("Rumbler");
            var g = r.g;
            r.input.usingGamepad = true;
            g.Run = new RunState(1, 2);
            g.Run.BeginFloor(2);
            g.LoadMap("floor");
            r.Frames(3);
            var pl = ((Floor)g.Map).player;
            pl.invuln = 0f;
            pl.TakeDamage(5f, new HitInfo { team = "enemy", hasDir = true, dir = Vec2.Right });
            Rig.Check(g.RumbleLow > 0f && g.RumbleHigh > 0f, "a hit rumbles the controller");
            g.OpenPanel("pause");
            Rig.Check(g.RumbleLow == 0f && g.RumbleHigh == 0f, "not while paused");
            g.ClosePanel();
            r.Frames(60);
            Rig.Check(g.RumbleLow == 0f, "and it stops by itself");
            g.Settings.vibration = false;
            pl.invuln = 0f;
            pl.TakeDamage(5f, new HitInfo { team = "enemy" });
            Rig.Check(g.RumbleLow == 0f, "the setting turns it off");
            g.Settings.vibration = true;
            r.input.usingGamepad = false;
            r.Frames(1);
            pl.invuln = 0f;
            pl.TakeDamage(5f, new HitInfo { team = "enemy" });
            Rig.Check(g.RumbleLow == 0f, "a keyboard player's pad, if any, stays still");
            Rig.Check(Settings.FromJson(Json.Write(new Settings { vibration = false }.ToJson())).vibration == false && Settings.FromJson("{}").vibration, "the setting is kept, and on by default");
        }
    }
}
