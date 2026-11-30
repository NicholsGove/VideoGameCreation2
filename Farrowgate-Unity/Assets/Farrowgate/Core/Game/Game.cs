// The game itself: state, the current map, the open panel, and the moments
// that cross systems (travelling through a gate, sleeping, dying, saving).
//
// The platform layer calls Update with a snapshot of the controls and then
// BuildFrame to get the picture. Everything in between is plain C#.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    /// What the game needs from the machine it runs on.
    public interface IHost
    {
        void PlaySfx(string name, float pitch, float volumeDb);
        bool HasSave();
        /// The newest save, or null.
        string LoadSave();
        /// An older save kept as a backup (1 is the newest backup), or null.
        string LoadBackup(int n);
        /// Write a save without ever leaving a half-written file behind,
        /// keeping the previous few as backups.
        void WriteSave(string text);
        void Quit();
        void ToggleFullscreen();
        /// Record a problem for later inspection.
        void Log(string text);
        /// The settings file (machine-wide, never part of a save), or null.
        string LoadSettings() => null;
        void WriteSettings(string text) { }
        /// Put the screen settings into effect (full screen, window size, VSync, frame limit).
        void ApplyDisplay(Settings s) { }
        /// Whether the game is in full screen now (when the settings leave it as launched).
        bool IsFullscreen() => false;
    }

    public sealed class Game
    {
        public const float DayStart = 6f;
        public const float HourSeconds = 40f;      // real seconds per in-game hour
        public const float Tick = 1f / 60f;

        public readonly Data Data;
        public readonly ArtDb Art;
        public readonly IHost Host;
        public Rng Rnd = new Rng(DateTime.UtcNow.Ticks);

        // PERMANENT state: saved, and never reset by a run ending.
        public PlayerState P;
        public WorldState W;
        // TEMPORARY state: the current expedition. Null at home. Never saved.
        public RunState Run;
        public readonly Rewards Rewards;
        public readonly Combat Combat;
        public readonly Drops Drops;
        public readonly Abilities Abilities;
        public readonly Powers Powers;                 // class superpowers (Core/Powers)
        public readonly Music Music;                   // which music plays (Core/Audio/Music.cs)
        public readonly Achievements Achievements;
        public MapBase Map;
        public Player Local;
        public bool InRegion, Started, ArriveFromGate;
        /// Where on the next map the player walks in ("" for its usual spot).
        public string ArriveAt = "";
        /// The map in use: "home", "road", "town" or "floor".
        public string MapKind = "";
        /// On the farm itself (building, farming tools, the workrooms).
        public bool AtFarm => Map is Home;
        /// The Farrowgate counter the player is being served at ("" anywhere else): set when its door is used, cleared when its panels close.
        public string Counter = "";
        public int PartySize = 1;                  // scaling hook for co-op; always 1 for now
        public float Clock, UiClock;
        public int Version;                        // bumps whenever state the interface shows has changed

        public Panel Panel;
        public readonly Hud Hud;
        public readonly Gui Gui;
        public bool Busy;
        public bool SfxEnabled = true;
        public BossBase ActiveBoss;
        public string ControlsDevice = "kb";
        public int EnemiesKilled;

        // fade and timed sequences
        Rgba fadeColor = Rgba.Black;
        float fadeAlpha, fadeFrom, fadeTo, fadeT, fadeTime;
        readonly List<SeqStep> seq = new List<SeqStep>();
        bool worldPaused;
        bool holdFire;
        float accumulator;
        readonly InputState pendingUi = new InputState();
        InputState lastInput = new InputState();

        sealed class SeqStep
        {
            public float wait;
            public Action act;
            public bool fade;
            public float alpha, time;
            public Rgba color;
        }

        /// Sound, comfort, readability and the keyboard (their own file, never the save).
        public Settings Settings;

        public void SaveSettings()
        {
            Settings.Version++;
            try { Host.WriteSettings(Json.Write(Settings.ToJson())); }
            catch (Exception e) { Report("writing the settings", e); }
        }

        // ------------------------------------------------------------ vibration
        // A short rumble on the controller in use: getting hurt, a perfect
        // dodge, a full charge, a keeper falling. The platform layer reads
        // RumbleLow/RumbleHigh every frame; nothing rumbles while paused, and
        // the setting turns it off altogether.
        float rumbleLow, rumbleHigh, rumbleT;

        public void Rumble(float low, float high, float seconds)
        {
            if (Settings == null || !Settings.vibration || !lastInput.usingGamepad) return;
            rumbleLow = Math.Max(rumbleT > 0f ? rumbleLow : 0f, Mth.Clamp(low, 0f, 1f));
            rumbleHigh = Math.Max(rumbleT > 0f ? rumbleHigh : 0f, Mth.Clamp(high, 0f, 1f));
            rumbleT = Math.Max(rumbleT, seconds);
        }

        bool RumbleNow => rumbleT > 0f && (previewRumble || (Panel == null && !worldPaused)) && Settings.vibration;
        bool previewRumble;

        /// A short rumble in the settings menu, to feel what vibration does.
        public void PreviewRumble()
        {
            if (!Settings.vibration || !lastInput.usingGamepad) return;
            rumbleLow = 0.35f;
            rumbleHigh = 0.35f;
            rumbleT = 0.25f;
            previewRumble = true;
        }

        /// Put the screen settings into effect.
        public void ApplyDisplay()
        {
            try { Host.ApplyDisplay(Settings); }
            catch (Exception e) { Report("changing the display", e); }
        }

        /// F11: full screen or a window, kept in the settings.
        public void ToggleFullscreen()
        {
            int now = Settings.fullscreen >= 0 ? Settings.fullscreen : (Host.IsFullscreen() ? 1 : 0);
            Settings.fullscreen = now == 1 ? 0 : 1;
            ApplyDisplay();
            SaveSettings();
        }
        public float RumbleLow => RumbleNow ? rumbleLow : 0f;
        public float RumbleHigh => RumbleNow ? rumbleHigh : 0f;

        /// The keyboard key pressed this frame (for rebinding), or "".
        public string LastKey => lastInput.lastKey ?? "";

        public Game(IFiles files, IHost host)
        {
            Host = host;
            try { Settings = Settings.FromJson(host.LoadSettings()); }
            catch (Exception) { Settings = new Settings(); }
            Data = new Data(files);
            Art = new ArtDb(files);
            foreach (var n in Data.npcs.Values) n.appearance = Art.FixLook(n.appearance);
            Hud = new Hud(this);
            Gui = new Gui(this);
            Rewards = new Rewards(this);
            Combat = new Combat(this);
            Drops = new Drops(this);
            // armor without a picture of its own shows its slot's picture
            foreach (var it in Data.items.Values)
                if (it.type == "armor" && !Art.icons.ContainsKey(it.id)) Art.iconAlias[it.id] = "armor_" + it.slot;
            foreach (var wd in Data.weapons.Values)
                if (!Art.icons.ContainsKey(wd.id)) Art.iconAlias[wd.id] = "weapon_" + wd.cls;
            Abilities = new Abilities(this);
            Powers = new Powers(this);
            Music = new Music(this);
            Achievements = new Achievements(this);
            foreach (var problem in Data.problems) Report("Data", new FormatException(problem));
        }

        // ------------------------------------------------------------ safety

        public int ProblemCount;
        public string LastProblem = "";

        /// Run one stage of a sequence so that a failure in it is recorded
        /// and does not stop the stages that follow.
        public bool Guard(string what, Action stage)
        {
            try
            {
                stage();
                return true;
            }
            catch (Exception e)
            {
                Report("While trying to " + what, e);
                return false;
            }
        }

        public void Report(string what, Exception e)
        {
            ProblemCount++;
            LastProblem = what + ": " + e.GetType().Name + ": " + e.Message;
            try { Host.Log(LastProblem + "\n" + e.StackTrace); }
            catch (Exception) { }
        }

        // ------------------------------------------------------------ events

        public void Toast(string text) { Hud.Toast(text); }

        public void Sfx(string name, float pitch = 1f, float db = 0f)
        {
            if (!SfxEnabled) return;
            var d = Settings != null ? Settings.Db(name, db) : db;
            if (d != null) Host.PlaySfx(name, pitch, d.Value);
        }

        public void Changed() { Version++; }

        /// A hit has shown what an enemy (or a keeper in one of its phases)
        /// thinks of an element. The first time, it is said over the target
        /// and kept for the Bestiary.
        public void Discover(string who, string element, float mult, Vec2 at)
        {
            if (P == null || string.IsNullOrEmpty(element) || !P.affinities.Add(who + ":" + element)) return;
            var col = mult <= 0f ? Rgba.Hex("b7a693") : mult < 1f ? Rgba.Hex("9fb4c8") : Rgba.Hex("f7d16d");
            if (Map != null) Map.bullets.Text(at, Elements.Word(mult) + " TO " + element.ToUpperInvariant(), col);
            RequestSave();
        }
        public void OnEnemyKilled(Enemy e)
        {
            EnemiesKilled++;
            if (Run != null) Run.kills++;
            Powers.OnEnemyKilled(e);
            OnBoonKill(e);
            Bestiary.OnKilled(this, e);
            if (e.group == Forest.BeastGroup) Development.BeastSlain(this);
            if (Map != null) Combat.OnFoeKilled(Map, e, e.maxHp);
        }

        public void BossStarted(BossBase b) { ActiveBoss = b; }
        public void BossEnded() { ActiveBoss = null; }

        // ------------------------------------------------------------ new game

        public Look DefaultLook() => new Look();

        public void NewGame(string playerName, Look look)
        {
            P = new PlayerState { g = this, name = playerName, appearance = Art.FixLook(look) };
            P.inv = new Dictionary<string, int> { { "seed_potato", 6 }, { "seed_stitchleaf", 4 }, { "wood", 30 }, { "stone", 6 }, { "bandage", 2 } };
            P.AddGear(P.NewGear("pistol_sidearm", Rank.E));
            P.AddGear(P.NewGear("melee_hatchet", Rank.E));
            P.offerSeed = Rnd.Int(int.MaxValue - 1) + 1;
            W = new WorldState();
            W.buildings = StartBuildings();
            W.npc["dee"] = new NpcState();
            Run = null;
            InRegion = false;
            Started = true;
            Changed();
        }

        /// A half-built shack: the player finishes the walls and adds a door.
        static List<Building> StartBuildings()
        {
            var b = new List<Building>();
            for (int x = 8; x < 15; x++)
                for (int y = 8; y < 12; y++)
                    b.Add(new Building { type = "floor", x = x, y = y });
            for (int x = 7; x < 16; x++) b.Add(new Building { type = "wall", x = x, y = 7 });
            for (int y = 8; y < 12; y++)
            {
                b.Add(new Building { type = "wall", x = 7, y = y });
                b.Add(new Building { type = "wall", x = 15, y = y });
            }
            b.Add(new Building { type = "bed", x = 9, y = 8 });
            b.Add(new Building { type = "chest", x = 11, y = 8 });
            b.Add(new Building { type = "workbench", x = 13, y = 8 });
            return b;
        }

        public string CostText(Dictionary<string, int> cost)
        {
            var parts = new List<string>();
            foreach (var kv in cost) parts.Add(kv.Value + " " + Data.NameOf(kv.Key));
            return string.Join(", ", parts);
        }

        // ------------------------------------------------------------ world

        public bool Flag(string name) => W.flags.Contains(name);

        public void SetFlag(string name)
        {
            if (W.flags.Contains(name)) return;
            W.flags.Add(name);
            Changed();
            if (Map != null) Map.OnFlag(name);
        }

        public void TickTime(float dt) { W.time = Math.Min(26f, W.time + dt / HourSeconds); }
        public float Hour() => Mth.Fmod(W.time, 24f);

        public bool IsNight()
        {
            float h = Hour();
            return h >= 20f || h < 6f;
        }

        public string TimeText()
        {
            float h = Hour();
            int mins = (int)((h - MathF.Floor(h)) * 60f) / 10 * 10;
            return ((int)h).ToString("00") + ":" + mins.ToString("00");
        }

        public void AdvanceDay()
        {
            W.day++;
            W.time = DayStart;
            Services.NewDay(this);
            foreach (var t in W.farm.Values)
            {
                if (t.crop != "" && t.w) t.g++;
                t.w = false;
            }
            P.hp = P.MaxHp();
            Changed();
            if (Map != null) Map.OnNewDay();
        }

        public bool CropReady(FarmTile t) => t.crop != "" && t.g >= Data.crops[t.crop].days;

        /// What the world remembers of someone (trust, talk, requests), made on first meeting.
        public NpcState NpcMemory(string npc)
        {
            if (!W.npc.TryGetValue(npc, out var st)) W.npc[npc] = st = new NpcState();
            return st;
        }

        public int TrustLevel(string npc)
        {
            int pts = NpcMemory(npc).points;
            var th = Data.npcs[npc].trustThresholds;
            int lvl = 0;
            for (int i = 0; i < th.Count; i++)
                if (pts >= th[i]) lvl = i;
            return lvl;
        }

        public void AddTrust(string npc, int n)
        {
            int before = TrustLevel(npc);
            NpcMemory(npc).points += n;
            if (TrustLevel(npc) > before) Toast(Data.npcs[npc].name + " trusts you more. (Trust " + TrustLevel(npc) + ")");
        }

        /// The slice's progression loop, shown on the HUD as the current goal.
        public string Objective()
        {
            if (!Flag("planted")) return "Till soil, plant seeds and water them (keys 3, 4, 5, then left click)";
            if (!Flag("visited_region")) return "Step through the Old Arch at the north of the farm";
            if (Run != null)
            {
                var fd = Data.Floor(Run.floor);
                string bossName = Data.bosses.TryGetValue(fd.boss, out var bd) ? bd.name : "the boss";
                if (!Run.bossDefeated) return "Floor " + Run.floor + ": find and defeat " + bossName + " in the field to the north";
                if (Data.IsEndless(Run.floor)) return "Endless " + (Run.floor - Data.FloorCount) + " cleared. Find the exit to go deeper, or go home by the gate";
                return Run.floor >= Data.FloorCount ? "The way home is open. Follow the Exit marker" : "Find the exit to floor " + (Run.floor + 1) + ". Follow the Exit marker, or go home by the gate";
            }
            if (!Flag("banked_loot")) return "Gather wood, ore and scrap beyond the gate, then place an anchor (" + Label(Act.Anchor) + ") or use the gate to bring it home";
            if (!Flag("bought_from_dee")) return "Visit Dee's stall (8:00 to 18:00): buy a gun, armor or an upgrade";
            if (P.highestFloor < Data.FloorCount) return "Climb the Cuttings through the Old Arch. Deepest floor cleared: " + P.highestFloor + " of " + Data.FloorCount;
            return "Every floor is cleared. The Cuttings regrow each time you step through.";
        }

        /// Short label for the current device, used in on-screen prompts.
        public string Label(Act a) => Label(a, lastInput.usingGamepad);

        /// A key's name as a player reads it ("Shift", not "LeftShift").
        static string KeyName(string k) => KeyWord(k);

        public static string KeyWord(string k)
        {
            switch (k)
            {
                case "LeftShift": case "RightShift": return "Shift";
                case "LeftCtrl": case "RightCtrl": case "LeftControl": case "RightControl": return "Ctrl";
                case "LeftAlt": case "RightAlt": return "Alt";
                case "LeftMeta": case "RightMeta": case "LeftWindows": case "RightWindows": return "Win";
                case "Escape": return "Esc";
                case "Backquote": return "`";
                case "Minus": return "-";
                case "Equals": return "=";
                case "LeftBracket": return "[";
                case "RightBracket": return "]";
                case "Backslash": return "\\";
                case "Semicolon": return ";";
                case "Quote": return "'";
                case "Comma": return ",";
                case "Period": return ".";
                case "Slash": return "/";
                case "CapsLock": return "Caps";
                case "Backspace": return "Bksp";
                case "ContextMenu": return "Menu";
                case "MouseLeft": return "Left click";
                case "MouseRight": return "Right click";
                case "MouseMiddle": return "Wheel click";
                case "MouseBack": return "Mouse 4";
                case "MouseForward": return "Mouse 5";
                case "UpArrow": return "Up";
                case "DownArrow": return "Down";
                case "LeftArrow": return "Left";
                case "RightArrow": return "Right";
                default: return k.StartsWith("Digit") ? k.Substring(5) : k.StartsWith("Alpha") ? k.Substring(5) : k;
            }
        }

        /// An action as a player reads it.
        public static string ActionName(Act a)
        {
            switch (a)
            {
                case Act.Interact: return "Interact";
                case Act.Reload: return "Reload";
                case Act.Dodge: return "Roll";
                case Act.Sprint: return "Sprint";
                case Act.Swap: return "Swap gun";
                case Act.Heal: return "Heal";
                case Act.Anchor: return "Anchor";
                case Act.Build: return "Build mode";
                case Act.Inventory: return "Pack";
                case Act.Ability1: return "Ability 1";
                case Act.Ability2: return "Ability 2";
                case Act.Ability3: return "Ability 3";
                case Act.Power: return "Class power";
                case Act.Ultimate: return "Ultimate";
                case Act.Hybrid: return "Hybrid power";
                case Act.ClassSwitch: return "Switch class";
                case Act.Command: return "Companion order";
                case Act.Fusion: return "Fusion";
                case Act.Form: return "Awakened form";
                case Act.Fire: return "Fire";
                case Act.Melee: return "Melee";
                case Act.Pause: return "Pause";
            }
            return a.ToString();
        }

        /// The controller in use: "xbox", "ps4" or "ps5".
        public string PadKind => lastInput.padKind ?? "xbox";

        /// The menu buttons in the controller's own words: "D-pad: move   Cross: select   Circle: back".
        public string PadHelp(string move, string accept, string back)
        {
            return "D-pad: " + move + "   " + PadWords("A", PadKind) + ": " + accept + "   " + PadWords("B", PadKind) + ": " + back;
        }

        /// The controller in use, as the player knows it: "Xbox", "PS4" or "PS5".
        public string PadName => lastInput.padKind == "ps5" ? "PS5" : lastInput.padKind == "ps4" ? "PS4" : "Xbox";

        /// An Xbox button name in the controller's own words: Cross, Circle,
        /// Square, Triangle, L1/R1/L2/R2, Options and the touchpad on PlayStation.
        public static string PadWords(string xbox, string kind)
        {
            if (kind != "ps4" && kind != "ps5") return xbox;
            var parts = xbox.Split('+');
            for (int i = 0; i < parts.Length; i++)
                switch (parts[i])
                {
                    case "A": parts[i] = "Cross"; break;
                    case "B": parts[i] = "Circle"; break;
                    case "X": parts[i] = "Square"; break;
                    case "Y": parts[i] = "Triangle"; break;
                    case "LB": parts[i] = "L1"; break;
                    case "RB": parts[i] = "R1"; break;
                    case "LT": parts[i] = "L2"; break;
                    case "RT": parts[i] = "R2"; break;
                    case "Start": parts[i] = "Options"; break;
                    case "Back": parts[i] = "Touchpad"; break;
                }
            return string.Join("+", parts);
        }

        public string Label(Act a, bool pad)
        {
            // the keyboard follows the player's own bindings
            if (!pad && Settings != null && Array.IndexOf(Settings.Rebindable, a) >= 0) return KeyName(Settings.Key(a));
            if (pad) return PadWords(Label(a, true, true), lastInput.padKind);
            return Label(a, false, true);
        }

        string Label(Act a, bool pad, bool raw)
        {
            switch (a)
            {
                case Act.Interact: return pad ? "A" : "E";
                case Act.Reload: return pad ? "X" : "R";
                case Act.Dodge: return pad ? "B" : "Space";
                case Act.Swap: return pad ? "Y" : "Q";
                case Act.Melee: return pad ? "RB" : "Right click";
                case Act.Fire: return pad ? "RT" : "Left click";
                case Act.Heal: return pad ? "D-pad up" : "H";
                case Act.Anchor: return pad ? "D-pad down" : "T";
                case Act.Build: return pad ? "D-pad right" : "B";
                case Act.Inventory: return pad ? "Back" : "Tab";
                case Act.Pause: return pad ? "Start" : "Esc";
                case Act.Sprint: return pad ? "L3" : "Shift";
                case Act.Ability1: return pad ? "LT+X" : "Z";
                case Act.Ability2: return pad ? "LT+Y" : "X";
                case Act.Ability3: return pad ? "LT+B" : "C";
                case Act.Power: return pad ? "LT+A" : "V";
                case Act.Ultimate: return pad ? "LT+RB" : "G";
                case Act.Hybrid: return pad ? "LT+Right" : "Y";
                case Act.ClassSwitch: return pad ? "D-pad left" : "N";
                case Act.Command: return pad ? "LT+Down" : "J";
                case Act.Fusion: return pad ? "LT+Up" : "U";
                case Act.Form: return pad ? "LT+Left" : "O";
                case Act.UiAccept: return pad ? "A" : "Enter";
                case Act.UiCancel: return pad ? "B" : "Esc";
            }
            return a.ToString();
        }

        // ------------------------------------------------------------ save / load

        public JObj ToJson()
        {
            return new JObj { { "version", Save.Version }, { "p", P.ToJson() }, { "w", Save.WorldToJson(W) } };
        }

        public void FromJson(JObj d)
        {
            d = Save.Migrate(d);
            P = PlayerState.FromJson(d.Obj("p"));
            P.g = this;
            P.appearance = Art.FixLook(P.appearance);
            P.AfterLoad();
            W = Save.WorldFromJson(d.Obj("w"));
            if (!W.npc.ContainsKey("dee")) W.npc["dee"] = new NpcState();
            Run = null;
            Started = true;
            Changed();
        }

        bool saveWanted;
        float saveCooldown;
        public int SavesWritten;
        public bool LoadedFromBackup;

        /// Ask for a save soon. Several requests close together (a level up
        /// and an equipment change in the same moment) become one write.
        public void RequestSave() { saveWanted = true; }

        /// Write the permanent state now. Safe to call at any moment: only
        /// PlayerState and WorldState are written, never the run in
        /// progress, so a save taken mid-floor loads as "at home with
        /// everything you had".
        public bool SaveGame()
        {
            if (!Started || P == null || W == null) return false;
            NotePlace();
            try
            {
                Host.WriteSave(SaveFile.Wrap(ToJson()));
                saveWanted = false;
                saveCooldown = 1.5f;
                SavesWritten++;
                return true;
            }
            catch (Exception e)
            {
                Report("While saving", e);
                return false;
            }
        }

        /// Remember where the player stands, so the save resumes there. Only the world
        /// beyond the dungeon: a save taken on a floor resumes at the farm, as it always has.
        void NotePlace()
        {
            if (Map == null || Map.player == null) return;
            if (!(Map is Home || Map is OpenMap || Map is Interior) || InRegion)
            {
                W.place = "";
                W.px = W.py = 0f;
                return;
            }
            W.place = MapKind;
            W.px = Map.player.pos.x;
            W.py = Map.player.pos.y;
        }

        /// The map a save resumes on: where it was taken, if that place is still there
        /// (and still open to the player); the farm otherwise.
        public string ResumeKind()
        {
            string k = W.place ?? "";
            if (k == "road" || k == "town" || k == "forest" || k == "home") return k;
            if (k == "capital") return Flag(Forest.AccessFlag) ? k : "home";
            if (k.StartsWith("interior:"))
            {
                string key = k.Substring(9);
                if (!Interior.Exists(this, key) || !Settlements.Stands(this, key)) return "home";
                if (Settlements.MapOf(key) == "capital" && !Flag(Forest.AccessFlag)) return "home";
                if (key == "palace" && !Interior.PalaceOpen(this)) return "home";
                return k;
            }
            return "home";
        }

        /// Where the player is, in words ("You are in Farrowgate").
        public string PlaceName()
        {
            switch (MapKind)
            {
                case "road": return "You are on the Farrow Road";
                case "town": return "You are in Farrowgate";
                case "forest": return "You are in the Northern Forest";
                case "capital": return "You are in the Grand Capital";
                case "home": return "You are at the farm";
            }
            if (MapKind.StartsWith("interior:")) return "You are in " + Settlements.TitleOf(MapKind.Substring(9));
            return "You are at the farm";
        }

        /// Build the map the save was taken on and put the player back on their spot
        /// (or at the map's own way in, if something now stands there).
        void Resume()
        {
            string kind = ResumeKind();
            ArriveAt = "resume";
            LoadMap(kind);
            var pl = Map?.player;
            if (pl == null || kind != W.place) return;
            var at = new Vec2(W.px, W.py);
            bool inside = at.x > MapBase.T && at.y > MapBase.T && at.x < (Map.width - 1) * MapBase.T && at.y < (Map.height - 1) * MapBase.T;
            if (inside && !Map.physics.Blocked(at, 5f)) pl.pos = at;
        }

        /// Load the newest save that is intact. A save that was cut short or
        /// altered fails its checksum and the next backup is tried instead.
        public bool LoadGame()
        {
            LoadedFromBackup = false;
            for (int slot = 0; slot <= SaveFile.Backups; slot++)
            {
                string text = null;
                try { text = slot == 0 ? Host.LoadSave() : Host.LoadBackup(slot); }
                catch (Exception e) { Report("While reading save " + slot, e); }
                if (string.IsNullOrEmpty(text)) continue;
                var d = SaveFile.Unwrap(text, out string problem);
                if (d == null)
                {
                    try { Host.Log("Save " + slot + " was not usable: " + problem); }
                    catch (Exception) { }
                    continue;
                }
                var keepP = P;
                var keepW = W;
                try
                {
                    FromJson(d);
                    LoadedFromBackup = slot > 0;
                    return true;
                }
                catch (Exception e)
                {
                    P = keepP;
                    W = keepW;
                    Report("While loading save " + slot, e);
                }
            }
            return false;
        }

        // ------------------------------------------------------------ the satchel

        static readonly Dictionary<string, int> NoSatchel = new Dictionary<string, int>();

        /// Finds not yet banked. Empty at home.
        public Dictionary<string, int> Satchel => Run != null ? Run.satchel : NoSatchel;
        public int SatchelCount() => Run != null ? Run.SatchelCount() : 0;

        /// Make everything in the satchel permanent.
        public int BankSatchel()
        {
            if (Run == null) return 0;
            int n = Run.BankInto(P);
            if (n > 0) SetFlag("banked_loot");
            Changed();
            return n;
        }

        // ------------------------------------------------------------ panels

        public void OpenPanelObject(Panel p)
        {
            Panel = p;
            p.g = this;
            Gui.Reset();
            worldPaused = true;
            ReturnToPause = false;
            ReturnToTitle = false;
        }

        public void ClosePanel()
        {
            Gui.CloseKeyboard();
            var was = Panel;
            bool back = ReturnToPause && was != null && was.name != "pause" && Map != null && !Busy;
            bool toTitle = ReturnToTitle && was != null && was.name != "title" && Map == null;
            ReturnToPause = false;
            ReturnToTitle = false;
            Panel = null;
            Counter = "";
            was?.OnClosed();
            worldPaused = Busy && pausedByFlow;
            holdFire = true;
            previewRumble = false;
            Changed();
            // a page of the pause menu goes back to the menu
            if (back && Panel == null) OpenPause(pauseFocus);
            if (toTitle && Panel == null)
            {
                ShowTitle();
                if (Panel is TitlePanel tp) tp.t = 5f;      // back from a page: no second entrance
            }
        }

        bool pausedByFlow;

        MenuPanel Menu(string title, string text, params MenuButton[] buttons)
        {
            return new MenuPanel { title = title, text = text, buttons = new List<MenuButton>(buttons) };
        }

        readonly List<string> queuedMessages = new List<string>();

        /// Show a message as soon as nothing else is on screen (several
        /// may be waiting: they are shown one after another).
        public void QueueMessage(string text) { queuedMessages.Add(text); }

        /// True while a menu the game opened by itself is waiting its turn.
        public bool HasQueued => queuedMessages.Count > 0 || (P != null && (P.choices > 0 || Powers.AwakeningDue || P.powers.pendingElement.Count > 0)) || (Run != null && Run.boonChoices > 0 && Map is Floor);

        float choiceDelay;

        /// Messages first, then any ability choice that has been earned.
        /// What the boons held do when something dies.
        void OnBoonKill(Enemy e)
        {
            if (Run == null || P == null) return;
            float haste = Boons.Sum(this, "kill_haste");
            if (haste > 0f && Local != null) Local.boonHasteT = 3f;
            float heal = Boons.Sum(this, "elite_heal");
            if (heal > 0f && e.IsElite) P.hp = Math.Min(P.MaxHp(), P.hp + P.MaxHp() * heal);
            if (e.IsMiniBoss && Rnd.Chance(Data.boons.miniChance)) Boons.GrantRandom(this, Rnd);
        }

        void ShowQueued()
        {
            if (Busy || Panel != null || Map == null || !Started) return;
            if (Local != null && Local.dead) return;
            if (queuedMessages.Count > 0)
            {
                string m = queuedMessages[0];
                queuedMessages.RemoveAt(0);
                OpenPanelObject(Menu("", m, new MenuButton("Continue", ClosePanel)));
                return;
            }
            // the awakening comes before anything else that is waiting, and an element after it
            if (Powers.AwakeningDue)
            {
                // the roll is made and saved here, by the game, not by the menu that shows it
                Powers.Awaken(Powers.Roll(new Rng(Rnd.Int(int.MaxValue))), Rnd);
                Music.Sting("awaken");
                SaveGame();
                OpenPanelObject(new AwakeningPanel());
                return;
            }
            if (Powers.NextReawakenLevel <= P.level)
            {
                // rolled and saved here, like the awakening; most rolls change nothing but the counter
                var gained = Powers.CheckReawaken(new Rng(Rnd.Int(int.MaxValue)));
                if (gained.Count > 0)
                {
                    Music.Sting("awaken");
                    SaveGame();
                    OpenPanelObject(new AwakeningPanel(gained));
                    return;
                }
            }
            if (P.powers.pendingElement.Count > 0)
            {
                OpenPanelObject(new ElementPanel(P.powers.pendingElement[0]));
                return;
            }
            if (Run != null && Run.boonChoices > 0 && Map is Floor)
            {
                OpenPanelObject(new BoonPanel());
                return;
            }
            if (P.choices > 0 && Data.abilityList.Count > 0)
            {
                // a breath after the level-up before the cards come up, and never in the middle of a boss dying
                choiceDelay += Tick;
                if (choiceDelay < 0.7f) return;
                if (Abilities.Offer().Count == 0)
                {
                    P.choices = 0;          // everything is learned and at its highest level
                    return;
                }
                choiceDelay = 0f;
                OpenPanelObject(new AbilityChoicePanel());
            }
            else choiceDelay = 0f;
        }

        public void Message(string text)
        {
            if (Busy && !deathFlow) return;
            OpenPanelObject(Menu("", text, new MenuButton("Continue", ClosePanel)));
        }

        public void OpenPanel(string name)
        {
            if (Busy) return;
            switch (name)
            {
                case "inventory": OpenPanelObject(new InventoryPanel()); break;
                case "craft": OpenPanelObject(new CraftPanel()); break;
                case "forge": OpenPanelObject(new CraftPanel("forge")); break;
                case "storage": OpenPanelObject(new StoragePanel()); break;
                case "creator_edit": OpenPanelObject(new CreatorPanel(true)); break;
                case "pause": OpenPause(0); break;
            }
        }

        public void OpenShop(string npc, string mode, ShopDef stock = null)
        {
            if (Busy) return;
            OpenPanelObject(new ShopPanel(npc, mode, stock));
        }

        public void OpenDialogue(Npc npc)
        {
            if (Busy) return;
            OpenPanelObject(new DialoguePanel(npc));
        }

        public void OpenAnchor()
        {
            if (Busy) return;
            int n = BankSatchel();
            RequestSave();
            string text = n > 0 ? "The stake hums. Your satchel is banked (" + n + " items made safe)." : "The stake hums. Nothing new to bank.";
            OpenPanelObject(Menu("Anchor", text, new MenuButton("Return home", AnchorHome), new MenuButton("Stay", ClosePanel)));
        }

        // ------------------------------------------------------------ the pause menu
        // A page opened from the pause menu goes back to it when it closes
        // (its own button, Esc or B), with the focus on the entry that opened it.

        public bool ReturnToPause;
        int pauseFocus;

        public void OpenPause(int focus)
        {
            ReturnToPause = false;
            pauseFocus = focus;
            OpenPanelObject(new PausePanel(focus));
            Sfx("ui_open");
        }

        public void OpenFromPause(Panel p, int focus)
        {
            pauseFocus = focus;
            OpenPanelObject(p);
            ReturnToPause = true;
        }

        public void SaveFromMenu()
        {
            ClosePanel();
            if (SaveGame()) Toast("Game saved.");
        }

        public void ShowControls()
        {
            OpenPanelObject(new ControlsPanel());
        }

        /// Every control as text (the Controls screen's list page).
        public string ControlsText()
        {
            string K(Act a) => Label(a, false);
            string text = "KEYBOARD AND MOUSE\nMove: WASD   Aim: mouse   Fire or use tool: left click\nMelee and gather: right click or F   Roll: " + K(Act.Dodge) + "   Sprint: " + K(Act.Sprint)
                + "\nReload: " + K(Act.Reload) + " (press again in the bright window for a clean reload)\nInteract: " + K(Act.Interact) + "   Heal: " + K(Act.Heal) + "   Swap gun: " + K(Act.Swap) + "   Slots: 1 to 5 or mouse wheel"
                + "\nAbilities: " + K(Act.Ability1) + ", " + K(Act.Ability2) + ", " + K(Act.Ability3) + "   Build mode: " + K(Act.Build) + "   Anchor: " + K(Act.Anchor) + "   Pack: " + K(Act.Inventory) + "   Pause: Esc"
                + "\nClass power: " + K(Act.Power) + "   Ultimate: " + K(Act.Ultimate) + "   Hybrid: " + K(Act.Hybrid) + "   Switch class or class panel: " + K(Act.ClassSwitch)
                + "\nCompanion order: " + K(Act.Command) + "   Fusion: " + K(Act.Fusion) + "   Awakened form: " + K(Act.Form) + "   Hold melee to charge"
                + "\nFull screen: F11   (keys can be changed in Settings)\n\n";
            string k = lastInput.padKind;
            string P(string x) => PadWords(x, k);
            text += "CONTROLLER (" + PadName + ")\nMove: left stick   Aim: right stick   Fire: " + P("RT") + "   Melee: " + P("RB") + " (hold to charge)"
                + "\nRoll: " + P("B") + "   Reload: " + P("X") + "   Interact: " + P("A") + "   Swap gun: " + P("Y") + "   Next slot: " + P("LB")
                + "\nHeal: D-pad up   Anchor: D-pad down   Build: D-pad right"
                + "\nAbilities: hold " + P("LT") + " and press " + P("X") + ", " + P("Y") + " or " + P("B")
                + "\nClass power: " + P("LT+A") + "   Ultimate: " + P("LT+RB") + "   Hybrid: " + P("LT+Right")
                + "\nSwitch class or class panel: D-pad left"
                + "\nCompanion order: " + P("LT+Down") + "   Fusion: " + P("LT+Up") + "   Awakened form: " + P("LT+Left")
                + "\nPack: " + (k == "ps4" || k == "ps5" ? "Touchpad or " + (k == "ps5" ? "Create" : "Share") : "View (Back)") + "   Pause: " + P("Start");
            return text;
        }

        public void QuitToTitle()
        {
            ClosePanel();
            SaveGame();
            ShowTitle();
        }

        // ------------------------------------------------------------ flow

        public void ShowTitle()
        {
            ClearMap();
            Run = null;
            InRegion = false;
            Started = false;
            ResetFlow();
            OpenPanelObject(new TitlePanel());
        }

        public void ShowCreator() { OpenPanelObject(new CreatorPanel(false)); }

        /// The game starting up: the studio's logo, then the title.
        public void ShowBoot()
        {
            ShowTitle();
            OpenPanelObject(new SplashPanel(ShowTitle));
        }

        /// New game: the story first, the first time on this computer, then the creator.
        public void BeginNewGame()
        {
            if (Settings.storySeen) ShowCreator();
            else ShowStory(true);
        }

        /// The story. Told before a new game (and remembered as seen), or again
        /// from the title, which it goes back to.
        public void ShowStory(bool thenCreator)
        {
            OpenPanelObject(new StoryPanel(() =>
            {
                if (!Settings.storySeen)
                {
                    Settings.storySeen = true;
                    SaveSettings();
                }
                if (thenCreator) ShowCreator();
                else ShowTitle();
            }));
        }

        /// A page opened from the title (settings, controls, credits) goes back to it.
        public bool ReturnToTitle;

        public void OpenFromTitle(Panel p)
        {
            OpenPanelObject(p);
            ReturnToTitle = true;
        }

        public void StartNewGame(string playerName, Look look)
        {
            NewGame(playerName, look);
            ClosePanel();
            LoadMap("home");
            SaveGame();
            Message("You wake beside the Old Arch with a name and nothing else.\n\nThis farm is yours now. The shack needs walls and a door (" + Label(Act.Build) + " for build mode). The soil needs seeds (keys 3, 4 and 5). Dee keeps a stall to the east.\n\nWhen you are ready, the arch to the north leads down into the Cuttings: twenty floors, each with its own keeper.");
        }

        public void ContinueGame()
        {
            if (!LoadGame())
            {
                Toast("Could not load the save.");
                return;
            }
            // a save resumes where it was taken (beyond the dungeon), rested
            P.hp = P.MaxHp();
            ClosePanel();
            Resume();
            Toast("Welcome back, " + P.name + ". Day " + W.day + "." + (MapKind != "home" ? " " + PlaceName() + "." : ""));
            if (LoadedFromBackup) Toast("The newest save was damaged, so an earlier one was loaded.");
        }

        void ClearMap()
        {
            // companions go with the map they were called on, and their cooldowns start
            if (P != null) Powers.OnMapLeft();
            Map = null;
            Local = null;
            ActiveBoss = null;
        }

        /// Build a map. "home" is the farm; "floor" is the current floor of
        /// the run (a run on floor 1 is started if there is none).
        public void LoadMap(string kind)
        {
            ClearMap();
            WeaponUniques.LastHitBy.Clear();
            bool floor = kind == "floor" || kind == "region";
            if (floor && Run == null)
            {
                Run = new RunState(Rnd.Int(int.MaxValue), 1);
                Run.BeginFloor(1);
            }
            if (!floor) Run = null;
            InRegion = floor;
            P.active = 0;
            MapKind = floor ? "floor" : kind;
            switch (kind)
            {
                case "road": Map = new Road(this); break;
                case "town": Map = new Town(this); break;
                case "forest": Map = new Forest(this); break;
                case "capital": Map = new Capital(this); break;
                default:
                    if (kind.StartsWith("interior:") && Interior.Exists(this, kind.Substring(9)))
                    {
                        Map = new Interior(this, kind.Substring(9));
                        break;
                    }
                    MapKind = floor ? "floor" : "home";
                    Map = floor ? (MapBase)new Floor(this, Run) : new Home(this);
                    break;
            }
            ArriveAt = "";
            Hud.ClearBoss();
            Changed();
        }

        void FadeTo(float alpha, Rgba color, float time)
        {
            seq.Add(new SeqStep { fade = true, alpha = alpha, color = color, time = time });
        }

        void Then(Action act) { seq.Add(new SeqStep { act = act }); }
        void Wait(float t) { seq.Add(new SeqStep { wait = t }); }

        /// Fade out, do something (usually build the next map), fade in.
        void Transition(Rgba col, Action change)
        {
            Busy = true;
            pausedByFlow = true;
            worldPaused = true;
            Sfx("gate");
            FadeTo(1f, col, 0.4f);
            Then(change);
            FadeTo(0f, col, 0.5f);
            Then(EndFlow);
        }

        /// Walk on to the next stretch of the world (the farm, the road, the town):
        /// a quick dip to dark and the player is there, at the matching edge.
        public void WalkTo(string kind, string arrive)
        {
            if (Busy || P == null) return;
            Busy = true;
            pausedByFlow = true;
            worldPaused = true;
            var dark = new Rgba(0.09f, 0.07f, 0.11f);
            FadeTo(1f, dark, 0.22f);
            Then(() =>
            {
                // the new map reads the arrival while it is built; LoadMap clears it after
                ArriveAt = arrive;
                LoadMap(kind);
                // the world beyond the dungeon is saved as the player walks it, so a quit resumes here
                if (!InRegion) RequestSave();
            });
            FadeTo(0f, dark, 0.3f);
            Then(EndFlow);
        }

        static readonly Rgba HomeLight = new Rgba(0.97f, 0.9f, 0.72f), FloorLight = new Rgba(0.72f, 0.9f, 0.93f);

        void EndFlow()
        {
            Busy = false;
            pausedByFlow = false;
            deathFlow = false;
            worldPaused = Panel != null;
        }

        void ResetFlow()
        {
            seq.Clear();
            queuedMessages.Clear();
            fadeTime = 0f;
            fadeAlpha = 0f;
            Busy = false;
            pausedByFlow = false;
            deathFlow = false;
            worldPaused = false;
            afterFlowMessage = null;
        }

        // ---- the expedition

        /// The floors a run may begin on: the first, and the one after each
        /// fifth floor whose keeper has been beaten.
        public List<int> StartFloors()
        {
            var o = new List<int> { 1 };
            for (int f = 5; f < Data.FloorCount; f += 5)
                if (P.highestFloor >= f) o.Add(f + 1);
            if (Flag("endless_unlocked")) o.Add(Data.FloorCount + 1);
            return o;
        }

        /// The Old Arch at home.
        public void OpenGate()
        {
            if (Busy) return;
            var starts = StartFloors();
            if (starts.Count == 1)
            {
                StartExpedition(1);
                return;
            }
            var buttons = new List<MenuButton>();
            foreach (int f in starts)
            {
                int ff = f;
                buttons.Add(new MenuButton(Data.IsEndless(f) ? "The Endless (best: " + P.endlessBest + ")" : "Floor " + f + ": " + Data.Floor(f).name, () => { ClosePanel(); StartExpedition(ff); }));
            }
            buttons.Add(new MenuButton("Stay", ClosePanel));
            OpenPanelObject(new MenuPanel
            {
                title = "The Old Arch", width = 260, buttonWidth = 200,
                text = "Deepest floor cleared: " + P.highestFloor + " of " + Data.FloorCount + ".\nEvery descent is grown fresh. What you carry and what you have learned stay yours.",
                buttons = buttons, name = "gate",
            });
        }

        /// Begin a fresh run. All temporary state starts from nothing.
        public void StartExpedition(int startFloor)
        {
            if (Busy) return;
            if (!StartFloors().Contains(startFloor)) startFloor = 1;
            Transition(FloorLight, () =>
            {
                Run = new RunState(Rnd.Int(int.MaxValue), startFloor);
                Run.BeginFloor(startFloor);
                LoadMap("floor");
                AnnounceFloor();
            });
        }

        void AnnounceFloor()
        {
            var fd = Data.Floor(Run.floor);
            Toast("Floor " + Run.floor + ": " + fd.name + ". " + fd.blurb);
            if (Map is Floor fl && fl.mods.active.Count > 0)
            {
                var parts = new List<string>();
                foreach (var id in fl.mods.active)
                {
                    var m = FloorMods.Def(id);
                    if (m != null) parts.Add(m.name + (m.reward != "" ? " (" + m.reward + ")" : ""));
                }
                Toast("This floor: " + string.Join(", ", parts) + ".");
            }
        }

        /// Through the exit: the next floor of the same run.
        public void NextFloor()
        {
            if (Busy || Run == null || !Run.bossDefeated) return;
            if (Run.floor == Data.FloorCount)
            {
                if (!Flag("endless_unlocked"))
                {
                    ReturnHome("You climb out of the Rootbed with everything you found. " + Data.FloorCount + " floors, all cleared.");
                    return;
                }
                // the top of the climb: home, or on into the Endless
                OpenPanelObject(Menu("The way out", "Twenty floors cleared. The Rootbed opens downward too: the Endless goes on as far as you can.",
                    new MenuButton("Climb out", () => { ClosePanel(); ReturnHome("You climb out of the Rootbed with everything you found. " + Data.FloorCount + " floors, all cleared."); }),
                    new MenuButton("Into the Endless", () => { ClosePanel(); Descend(); }),
                    new MenuButton("Not yet", ClosePanel)));
                return;
            }
            Descend();
        }

        void Descend()
        {
            Transition(FloorLight, () =>
            {
                BankSatchel();
                Run.BeginFloor(Run.floor + 1);
                // a breath between floors
                P.hp = Math.Min(P.MaxHp(), P.hp + P.MaxHp() * 0.3f);
                LoadMap("floor");
                AnnounceFloor();
                SaveGame();
            });
        }

        /// Home by the gate or an anchor. The satchel is banked, the run is
        /// over, and only the run: nothing permanent is reset.
        public void ReturnHome(string message = null)
        {
            if (Busy && !deathFlow) return;
            ArriveFromGate = true;
            Transition(HomeLight, () =>
            {
                int banked = BankSatchel();
                int reached = Run != null ? Run.floor : 0;
                Run = null;
                LoadMap("home");
                SaveGame();
                if (message != null) afterFlowMessage = message;
                else Toast("Home. " + banked + " items banked. Game saved." + (reached > 0 ? " The Cuttings will have regrown when you return." : ""));
            });
        }

        /// Kept for older call sites: "home" goes home, anything else opens the gate.
        public void Travel(string kind)
        {
            if (kind == "home") ReturnHome();
            else OpenGate();
        }

        /// A floor's boss is down: the permanent record of it.
        public void FloorCompleted(Floor floor, BossBase boss)
        {
            if (Run == null) return;
            Run.bossDefeated = true;
            Run.floorsCleared++;
            if (Data.IsEndless(Run.floor))
            {
                int depth = Run.floor - Data.FloorCount;
                P.endlessBest = Math.Max(P.endlessBest, depth);
                // every few floors of the Endless: something to show for it
                if (depth % Data.boons.endlessEvery == 0)
                {
                    Run.boonChoices++;
                    P.AddItem("tallies", 200 * depth);
                    Cosmetics.GrantRandom(this, "treasure");
                    Toast("Endless " + depth + ": a milestone. 200 x " + depth + " tallies, a keepsake, and another boon.");
                }
            }
            else P.highestFloor = Math.Max(P.highestFloor, Run.floor);
            if (Run.floor == Data.FloorCount && !Flag("endless_unlocked"))
            {
                SetFlag("endless_unlocked");
                queuedMessages.Add("THE ENDLESS CHALLENGE\n\nThe Cuttings do not stop at the Rootbed. From now on the exit on floor 20, and the Old Arch at home, can take you on to floor 21 and further, as deep as you can go.");
            }
            // a keeper's death always offers a boon for the rest of the climb
            Run.boonChoices++;
            Powers.OnBossKilled();
            P.bossKills[boss.def.id] = (P.bossKills.TryGetValue(boss.def.id, out var k) ? k : 0) + 1;
            SetFlag("boss_" + boss.def.id + "_dead");
            if (boss.def.id == "old_harrow") SetFlag("boss_harrow_dead");
            // completing a floor is a safe point: everything found so far is kept
            BankSatchel();
            Changed();
        }

        public void AnchorHome()
        {
            ClosePanel();
            ReturnHome();
        }

        /// Why the pause menu cannot take the player home by anchor now ("" when it can).
        public string AnchorFromPauseBlock()
        {
            if (!InRegion || !(Map is Floor f)) return "You are already home.";
            if (f.arenaState == "fight") return "The anchor will not hold while the keeper is awake.";
            if (P.anchors <= 0) return "No anchor stakes left. Craft more at the workbench.";
            return "";
        }

        /// The pause menu's way home: one anchor stake, the satchel banked first, as at a stake.
        public void AnchorFromPause()
        {
            if (AnchorFromPauseBlock().Length > 0) return;
            P.anchors--;
            int n = BankSatchel();
            ClosePanel();
            ReturnHome(n > 0 ? "The stake took hold and pulled you home. Your satchel was banked (" + n + " items)." : null);
        }

        public void Sleep()
        {
            if (Busy || InRegion) return;
            Busy = true;
            pausedByFlow = true;
            worldPaused = true;
            var col = new Rgba(0.05f, 0.04f, 0.08f);
            FadeTo(1f, col, 0.5f);
            Then(() =>
            {
                AdvanceDay();
                SaveGame();
                Sfx("levelup", 0.7f, -8f);
            });
            FadeTo(0f, col, 0.6f);
            Then(() =>
            {
                EndFlow();
                Toast("Day " + W.day + ". Crops you watered have grown. Game saved.");
            });
        }

        bool deathFlow;

        public void OnPlayerDied(Player pl)
        {
            if (Busy) return;
            Busy = true;
            deathFlow = true;
            pausedByFlow = false;
            Music.Sting("defeat");
            Wait(1.6f);
            Then(() =>
            {
                int lost = Run != null ? Run.LoseHalf() : 0;
                P.hp = P.MaxHp();
                string msg = "The Old Arch grew you back.\n\nYour level, your gear and your money are untouched.";
                if (lost > 0) msg += " Half of what was in your satchel (" + lost + " items) stayed where you fell; the rest came home with you.";
                msg += "\n\nThe run is over. The Cuttings will have regrown when you go back.";
                ReturnHome(msg);
            });
        }

        string afterFlowMessage;

        // ------------------------------------------------------------ recovery

        float lastRecoverAt = -100f;
        int recoverStreak;

        /// Something threw an error the game did not expect. Rather than
        /// freeze, put the player back at the farm from the last good save
        /// and say so. Throws again only when recovery itself keeps failing.
        public void Recover(Exception e)
        {
            Report("Unexpected error", e);
            recoverStreak = UiClock - lastRecoverAt < 5f ? recoverStreak + 1 : 1;
            lastRecoverAt = UiClock;
            if (recoverStreak >= 3) throw new InvalidOperationException("The game could not recover: " + LastProblem, e);
            ResetFlow();
            Panel = null;
            Gui.Reset();
            ClearMap();
            Run = null;
            InRegion = false;
            bool hadGame = Started;
            if (hadGame && LoadGame())
            {
                P.hp = P.MaxHp();
                LoadMap("home");
                Message("Something went wrong, so the Old Arch pulled you home.\n\nYou are back at the farm with everything from your last save. Nothing permanent was lost; the run you were on is over.\n\n(The details were written to the game's log.)");
            }
            else ShowTitle();
        }

        // ------------------------------------------------------------ frame

        /// Advance by real time. Runs the simulation in fixed 60 Hz ticks so
        /// it behaves the same at any frame rate.
        public void Update(float dt, InputState raw)
        {
            accumulator += Math.Min(dt, 0.1f);
            bool first = true;
            try
            {
                while (accumulator >= Tick)
                {
                    accumulator -= Tick;
                    StepTick(raw, first);
                    if (first)
                    {
                        first = false;
                        raw.ClearPressed();
                    }
                }
            }
            catch (Exception e)
            {
                // an error nobody planned for: do not freeze, go home
                accumulator = 0f;
                raw.ClearPressed();
                Recover(e);
            }
        }

        /// BuildFrame with the same safety net as Update.
        public void SafeBuildFrame(Frame f, int viewW, int viewH)
        {
            try
            {
                BuildFrame(f, viewW, viewH);
            }
            catch (Exception e)
            {
                Recover(e);
                f.Begin(viewW, viewH);
            }
        }

        /// One fixed tick with a snapshot of the controls.
        public void StepTick(InputState input, bool latchUi = true)
        {
            lastInput = input;
            UiClock += Tick;
            if (latchUi) LatchUi(input);

            if (input.Pressed(Act.Fullscreen)) ToggleFullscreen();

            // timed sequences: fades, travel, sleep, death
            if (fadeTime > 0f)
            {
                fadeT += Tick;
                float k = Mth.Clamp(fadeT / fadeTime, 0f, 1f);
                fadeAlpha = Mth.Lerp(fadeFrom, fadeTo, k);
                if (k >= 1f) fadeTime = 0f;
            }
            while (fadeTime <= 0f && seq.Count > 0)
            {
                var s = seq[0];
                if (s.wait > 0f)
                {
                    s.wait -= Tick;
                    break;
                }
                seq.RemoveAt(0);
                if (s.fade)
                {
                    fadeColor = s.color;
                    fadeFrom = fadeAlpha;
                    fadeTo = s.alpha;
                    fadeT = 0f;
                    fadeTime = s.time;
                }
                else if (s.act != null) s.act();
            }
            if (!Busy && afterFlowMessage != null)
            {
                string m = afterFlowMessage;
                afterFlowMessage = null;
                Message(m);
            }
            ShowQueued();

            if (!Busy)
            {
                if (Gui.KeyboardOpen && (input.Pressed(Act.Pause) || input.Pressed(Act.UiCancel))) Gui.CloseKeyboard();
                else if (input.Pressed(Act.Pause))
                {
                    if (Panel != null) Back();
                    else if (Map != null) OpenPanel("pause");
                }
                else if (input.Pressed(Act.Inventory))
                {
                    if (Panel == null && Map != null) OpenPanel("inventory");
                    else if (Panel != null && Panel.name == "inventory") ClosePanel();
                }
                else if (input.Pressed(Act.UiCancel) && Panel != null) Back();
            }

            Hud.Step(Tick);
            Guard("choose the music", () => Music.Step(Tick));
            Achievements.Step(Tick);
            rumbleT = Math.Max(0f, rumbleT - Tick);
            if (Map != null && !worldPaused && Panel == null)
            {
                Clock += Tick;
                Powers.Step(Tick);
                if (Local != null)
                {
                    input.mouseWorld = Map.camera + input.mouseUi;
                    if (holdFire)
                    {
                        // a click that closed a menu must not also fire the gun
                        if (!input.Held(Act.Fire) && !input.Held(Act.Melee) && !input.Held(Act.Interact)) holdFire = false;
                        else
                        {
                            input = Suppressed(input);
                        }
                    }
                    Local.input = input;
                }
                Map.Step(Tick);
            }
            saveCooldown = Math.Max(0f, saveCooldown - Tick);
            if (saveWanted && saveCooldown <= 0f && Started && !deathFlow) SaveGame();
        }

        /// Esc or B over a menu: the menu may take it (a box inside it closes, a key stops waiting); otherwise it closes.
        void Back()
        {
            if (Panel == null || !Panel.closable) return;
            var p = Panel;
            if (p.OnBack()) { Sfx("ui_back"); return; }
            ClosePanel();
            Sfx("ui_back");
        }

        InputState quiet = new InputState();

        InputState Suppressed(InputState src)
        {
            quiet.move = src.move;
            quiet.aimStick = src.aimStick;
            quiet.mouseUi = src.mouseUi;
            quiet.mouseWorld = src.mouseWorld;
            quiet.usingGamepad = src.usingGamepad;
            Array.Copy(src.held, quiet.held, src.held.Length);
            Array.Copy(src.pressed, quiet.pressed, src.pressed.Length);
            foreach (var a in new[] { Act.Fire, Act.Melee, Act.Interact })
            {
                quiet.held[(int)a] = false;
                quiet.pressed[(int)a] = false;
            }
            return quiet;
        }

        void LatchUi(InputState input)
        {
            pendingUi.mouseUi = input.mouseUi;
            pendingUi.usingGamepad = input.usingGamepad;
            pendingUi.wheel += input.wheel;
            pendingUi.text += input.text;
            for (int i = 0; i < input.pressed.Length; i++)
            {
                if (input.pressed[i]) pendingUi.pressed[i] = true;
                pendingUi.held[i] = input.held[i];
            }
        }

        /// Fill a frame with the current picture.
        public void BuildFrame(Frame f, int viewW, int viewH)
        {
            f.Begin(viewW, viewH);
            if (Map != null)
            {
                Map.Draw(f);
                f.world.Sort();
            }
            var ui = f.ui;
            ui.layer = 0;
            ui.key = 0;
            if (Map != null && Started) Hud.Draw(ui, viewW, viewH);
            if (Panel != null)
            {
                var p = Panel;
                Gui.Begin(ui, pendingUi, viewW, viewH);
                p.Build(Gui, viewW, viewH);
                Gui.End();
            }
            pendingUi.ClearPressed();
            if (fadeAlpha > 0.001f) ui.Rect(0, 0, viewW, viewH, fadeColor.WithA(fadeAlpha));
            // the pointer is part of the art: a crosshair in play, an arrow in menus
            if (!lastInput.usingGamepad)
            {
                Vec2 m = lastInput.mouseUi.Round();
                if (Panel != null || Map == null) ui.Ui("pointer", m.x, m.y);
                else ui.Ui("cross", m.x - 6, m.y - 6);
            }
        }
    }
}
