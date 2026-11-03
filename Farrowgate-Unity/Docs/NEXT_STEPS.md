# Where we stopped (23 October 2026)

## State
- Every system from the RPG-expansion prompt is in. See `CONTENT_GUIDE.md`.
- Difficulty climbs every floor and every 10 levels, and enemy and boss speed climbs too
  (`Difficulty.ForFloor` in `RunState.cs`).
- The superpower system is in: awakening, Knight, Mage, Summoner, Dual and All Class,
  evolution and shrines. See `POWERS_PLAN.md` for the design, the controls and the cooldown rules.
- Legendary class relics (2 per class) and 3 secret class dungeons are in. See `POWERS_PLAN.md`.
- The Master Implementation Prompt has been worked through, milestones 1 to 9. See `MASTER_PLAN.md` for what was added, the controls, the save notes and the limits.
- All 104 smoke checks and all 103 unit tests pass. They were run on 23 October.
- The Windows build was rebuilt on 23 October: `Builds/Windows/Farrowgate.exe`
  (or "Play Farrowgate (Unity).bat").

- 24 October: added a new pause menu, a Controls screen with device pictures, tabbed settings, music for every
  situation (with cues), achievements and controller aim assist. See `MENUS_MUSIC_AIM.md`. 120 unit tests pass.

- 3 November: the Aether Studios logo plays on every launch (any key skips it). The story (5 slides) is told once before
  the first new game on a computer (`story_seen` in settings.json) and can be replayed from the title. The title follows
  the clock (morning, day, sunset, night), the arch glows, a save's character stands by it with a card, and the menu has
  Story, Settings, Controls and Credits. The code is in `Core/Ui/Intro.cs` and `TitlePanel` in `Core/Ui/Screens.cs`;
  the tests are in `IntroTests.cs`. 129 tests pass.

## Next
0. Done 25 October: the odds are the ordered ones (All 0.001%, Dual 1%), and reawakenings
   were added (see `POWERS_PLAN.md`).
1. Playtest the powers: the awakening at level 5, each class, companions, the shrines on floors 9 to 20.
2. Balance power damage and cooldowns (`Content/data/powers.json`), plus everything else.
3. Playtest a secret dungeon from floor 5 onwards: the hidden door, the waves, the guardian, and the relic tab in the class panel.

## Playtest checklist
- Check the new enemies, biome hazards, modifiers, mini-bosses, named weapons, the forge and
  cosmetics.
- Check the power bar beside the hotbar, the class panel (N) and the shrines.

## Art rebuild on Windows
In `Tools/artgen`, run `python build_all.py`. That command also merges every pack.
Afterwards, restore `Assets/StreamingAssets/fg/art/ui/ui.png` and `ui.json` from the
original. Fonts render one pixel differently on Windows.
