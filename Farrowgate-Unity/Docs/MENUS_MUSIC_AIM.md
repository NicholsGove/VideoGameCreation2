# Pause menu, controls, settings, music and aim assist (24 October 2026)

This covers the work from the "pause menu, settings, music and controller aim assist" prompt.

## What the project already had (the audit)
- **The menus** are not Unity UI. They are an immediate-mode kit in `Core/Ui/Gui.cs`, drawn into the game's own 480x270 pixel picture. There is no Canvas, no EventSystem and no prefabs.
- **Pausing** happens through `Game.worldPaused`: while any panel is open the map does not step. `Time.timeScale` is never used. The music player reads unscaled time, so it keeps running while paused.
- **Input** comes from the Input System package (`Unity/InputReader.cs`), with a legacy fallback. The core gets a plain `InputState`. The controller type (Xbox, PS4 or PS5) is read from the device class. Keyboard rebinding already existed in Settings.
- **Audio:**
  - Sound effects are synthesised in code (`Core/Audio/SfxSynth.cs`).
  - There was no music, no music manager and no AudioMixer.
- **Settings** live in their own `settings.json`, separate from the save (`IHost.LoadSettings`/`WriteSettings`).
- **Achievements:** there was no system, only a trophy case computed from the record (`TrophyPanel.All`).

## Pause menu (`Core/Ui/PauseMenu.cs`)
- **Layout:** a column of entries on the left. On the right is a card with the character's name, level, HP and XP bars, money, anchors, class, where they are and the next objective. Under it is a help line for the entry in focus, and the buttons in the current device's own words.
- **Entries:**
  - Resume, Pack & gear, Abilities, Class & powers, Journal (quests), Bestiary, Achievements, Saved builds, Controls, Settings, Save game.
  - Return to farm appears on floors only. It uses one anchor stake.
  - Quit to title, Quit game.
- **Locked entries:** an entry that cannot be used now is faded with a lock and says why. Examples are the class page before the awakening, and going home with no stakes or during a keeper's fight. Choosing it plays the error sound.
- **Confirmations:** Quit to title, Quit game and Return to farm ask first. Esc or B dismisses the question.
- **Returning:** a page opened from the menu comes back to it, with its entry still in focus (`Game.OpenFromPause`, `ReturnToPause`).
- **No map entry:** the game has no map screen to open, so the menu does not offer one.
- **Sounds:** `ui_move`, `ui`, `ui_back`, `ui_error` and `ui_open` (`SfxSynth`). They all follow the Menus volume.

## Controls screen (`Core/Ui/ControlsPanel.cs`)
- **The pictures:** a keyboard, a mouse, a DualSense and an Xbox controller.
  - All four are pixel art drawn by `Tools/artgen/devices.py`, into `art/ui/devices.png`.
  - Every key's rectangle and every button's centre is in `devices.json`.
  - Nothing was downloaded. Sony's and Microsoft's controller images are their copyright, and photos would not suit a 480x270 pixel picture.
- **Keyboard & mouse page:**
  - Every bound key is tinted by category: move, fight, skills, world, menus.
  - A legend lists every action with its key.
  - Pointing at an action lights its keys. Pointing at a key lights its actions.
  - Choosing a rebindable action changes its key right there.
- **PlayStation and Xbox pages:**
  - Every button has a label and a leader line, in that pad's own names.
  - "Show L2 layer" (or LT layer) swaps in what the buttons do with the trigger held.
- **List page:** every control as text.
- **Following the device:** the screen opens on the device in use (marked *). It follows a device change until the player picks a page themselves.
- **When prompts switch:** a controller keeps the prompts until the mouse moves at least 14 screen pixels in one frame, or a key or click happens. This is `InputReader.MouseWakePixels`.
- **Rebinding** (shared `Rebinder` in `Settings.cs`):
  - It waits for a key. Esc or B cancels.
  - Movement and menu keys are refused, with a reason.
  - If the key belongs to another action, it asks "Swap?" before swapping the two, so no action is ever left without a key.
  - Mouse 4, Mouse 5 and the wheel click can be bound.
  - Keys can be reset to their defaults.

## Settings (`Core/Game/Settings.cs`)
Each change is saved at once. Every tab has a reset with a confirmation. The help line explains the row under the pointer or the focus. The left shoulder button steps through the tabs.

| Tab | Settings |
|---|---|
| Audio | Master, Music, Effects, Menus. Each slider previews itself; dragging Music unmuffles the paused music for a moment. Shows the track playing. |
| Display | Screen (window or full screen), Window size, VSync, Frame limit. A screen change must be kept within 12 s, or it goes back by itself. |
| Gameplay | Aim assist (Off/Low/Medium), Aim slowdown, Stick dead zone, Controller vibration (a short rumble when turned on), Damage numbers |
| Accessibility | Screen shake, Reduce flashing, Status letters, Sprint (hold or toggle), Picture size (a smaller picture shows more world), and a "Change keys" shortcut |
| Keys | Every rebindable action |

- **Robustness:** a missing setting starts at its default, an out-of-range value is pulled back into range, and nonsense in the file gives the defaults.
- **F11** now goes through the same full screen setting, so it is kept too.
- **Not offered, because nothing in the game would change:**
  - Camera, mouse and look sensitivity, and invert look: the camera follows the player, and the mouse is an absolute pointer.
  - A quality preset: there is one renderer, with no levels.
  - Ambient and voice volume: the game has no ambient or voice audio.

## Music (`Core/Audio/Music.cs` decides, `Unity/MusicPlayer.cs` plays)
- **The soundtrack** was composed and rendered by `Tools/music/compose.py`, all from code with no samples. It goes to `Assets/Resources/Music/*.wav`. Unity compresses it to Vorbis on import (`Editor/MusicImport.cs`).
- **Data:** which tracks belong to which situation is in `Content/data/music.json`. Without that file, the built-in defaults are used.

| Situation | Track(s) |
|---|---|
| Title screen | `title` |
| Farm by day / by night (20:00-05:00) | `farm_day`, `farm_night` |
| Farrowgate by day / by night, and its rooms (the road keeps the farm's) | `town_day`, `town_night` |
| The Northern Forest by day / by night | `forest_day`, `farm_night` |
| The Grand Capital by day / by night, and its rooms | `capital_day`, `town_night` |
| Floors 1-7 / 8-14 / 15+ and the Endless | `explore_shallow`, `explore_deep`, `explore_abyss` |
| Inside a found secret sanctum | `sanctum` |
| An enemy that has noticed you, within 230 px (also farm raids) | `combat_a` or `combat_b` (never the same twice running) |
| An elite or mini-boss among them | `elite` |
| A keeper's fight | `boss_a` or `boss_b`, plus an intensity layer that comes in when the keeper reaches phase 2 or 60% HP |
| The last keeper (floor 20) | `boss_final` plus its layer |

- **Priority**, highest first: keeper > elite > fight > sanctum > floor or farm.
  - A minor enemy never replaces a keeper's music.
  - Fight music lingers 6 s after the last enemy.
  - A gate clears the fight state.
- **Pausing** ducks the music to 55% and muffles it with a low-pass filter. The track is never changed or restarted.
- **Resuming:** farm, floor, sanctum and title tracks pick up where they stopped if left less than 90 s ago.
- **Stings** are short cues over the music. Only one plays at a time, and a new one only replaces one of lower priority:

| Sting | When |
|---|---|
| `achievement` | An achievement is unlocked. Over a keeper's music it plays quieter and does not duck the fight music. |
| `secret` | A hidden sanctum door is found, or a legendary relic is won |
| `victory` | A keeper is beaten (this is also the floor's completion) |
| `awaken` | The class awakening, or a companion's evolution |
| `defeat` | The player falls (the music goes silent under it) |

- **Achievements** (`Core/Game/Achievements.cs`) use the trophy case, which gained 5 new entries.
  - A new one gives a toast and the sting. Several at once give one toast.
  - Announced names are kept in the save (`trophies_seen`).
  - An older save records what it had already done without any fanfare.

### Testing each category in the game
1. **Title:** start the game.
2. **Farm by day:** continue or start a game.
3. **Farm at night:** sleep or wait until 20:00.
4. **Floors:** walk through the Old Arch. Floor 8 and floor 15 change the track.
5. **Fights:** let a monster notice you, then walk away and wait 6 s. An elite or a mini-boss gives `elite`.
6. **Keepers:** enter a keeper's field, and hurt it below 60% for the layer.
7. **Victory:** beat the keeper.
8. **Secret:** open a sanctum's hidden door, from floor 5 on. Inside, `sanctum` plays.
9. **Awakening:** reach level 5. **Defeat:** fall.
10. **Achievements:** for example, reach level 25.
11. **Pausing:** press Esc during any of them. The music muffles and the track does not restart.
12. **Settings:** Settings > Audio > Music changes the volume live.

## Aim assist (`Core/World/Player.Aim.cs`)
- **Scope:** controller only. The default is Low; Off and Medium are in Settings > Gameplay.
- **Correction:** when the stick already points close to an enemy, the aim bends part of the way toward it.
  - The cone is 7° on Low and 11° on Medium.
  - The pull is 35% on Low and 60% on Medium.
  - It eases in at a rate of 12/s, so it never snaps.
  - An aim that already crosses the target gets no bend.
- **Slowdown:** near a target the aim follows the stick a little behind, so a sweep lingers on it.
  - This is "Aim slowdown" (0-100%, 50% by default).
- **Valid targets** must be alive, hittable, not cloaked or lurking, and within the weapon's range: 90 px for melee, up to 320 px for guns.
  - The line of sight must be clear: a wall in between rules a target out.
  - The current target is kept unless another is clearly better (a 30% better score), so the aim is never dragged between enemies.
  - Targets are looked for 10 times a second.
- **Never:** it never fires, never touches the mouse, and never affects movement or menus.
- **Bullets** are unchanged: nothing homes or curves.
- **Stick dead zone** (10-50%, 30% by default) sets how far the right stick must move before it aims.
- **To change the strength:** Settings > Gameplay > Aim assist and Aim slowdown.
  - The cone angles and pull strengths are `Settings.AssistAngle` and `AssistPull`.
  - The easing and query interval are `Player.AssistEase` and `AssistQueryEvery`.

## Persistence
- Everything above is in `settings.json` in Unity's persistent data folder, never in the save.
- It is written on every change, and read once at start-up, before the first frame. The screen mode is applied then.
- The fields are:
  - Sound: `music`, plus the earlier volumes.
  - Screen: `fullscreen` (-1 means as launched), `window_size`, `vsync`, `fps_cap`, `pixel_scale`.
  - Aiming: `aim_assist`, `aim_slowdown`, `stick_deadzone`.
  - Comfort: `shake`, `reduce_flashing`, `numbers`, `sprint_toggle`, `status_labels`, `vibration`.
  - Keys: `binds`.

## Tests
- **`Core/Tests/MenuAudioTests.cs`** has 13 tests:
  - The pause pages and focus return, opening and closing 50 times, the way home, and the quit question.
  - The control pictures and bindings.
  - Settings: the file, pad use, the display revert, and rebind clashes.
  - Music states, and pausing with stings.
  - Aim assist.
  - Achievements.
- **The smoke run** now also checks that all 21 music clips load, and takes screenshots of every page.

## Limits and what is left
- **Controller rebinding** is not offered: the pad layout is fixed in `InputReader.Read`. A foundation would be a pad table in Settings that maps actions to buttons, read by `InputReader`.
- **Sound in a real playthrough:** the music and the menus pass every automated check. The sound has not yet been heard on real speakers or with real pads in a full playthrough. Volumes may want tuning (`music.json`: `volume`, `pause_duck`, and each sting's `duck`).
- **The music is procedural:** composed and synthesised in code. It can be replaced track by track by dropping a WAV with the same name into `Assets/Resources/Music`.
