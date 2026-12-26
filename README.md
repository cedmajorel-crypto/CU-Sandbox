# CU Sandbox

A sandbox for **Casualties: Unknown**: test anything, and your real run never gets flagged as cheated.

I made this while working on my other mod, CU Emotes. I needed to test my emotes on every character, but I hadn't unlocked them all, and cheating my way there would have flagged my real run. So I built a sandbox that lives next to your real game and never touches it.

**Download on Nexus Mods:** https://www.nexusmods.com/scavprototype/mods/1295

[Français](README_FR.md) · [简体中文](README_ZH.md)

## Requirements

- Casualties: Unknown 1.0.2 or 1.1.0 (full game) or the free demo, on Windows.
  Practice in your own run needs the full game 1.1.0.
- BepInEx 5.4.23.5 (Windows x64):  
  https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip
- No other mod is needed.

Step-by-step help for the BepInEx download (Assets, traps): appendix at the end
of this file.

## Installation

Game closed:

1. Find the game folder: in Steam, right-click the game > Manage > Browse local
   files. It is the folder that contains `CasualtiesUnknown.exe`.
2. Extract the BepInEx .zip file into the game folder, launch the game once,
   then close it.
3. Open the CU Sandbox .zip file and copy the `CUSandbox` folder into
   `BepInEx\plugins\` (in the game folder). You get `BepInEx\plugins\CUSandbox\`,
   with `CUSandbox.dll` and the `Locales` folder inside.

**Demo**: same steps in the demo's folder (`Casualties Unknown Demo`). Each
game needs its own BepInEx and its own copy of CU Sandbox.

**Uninstall**: delete `BepInEx\plugins\CUSandbox\` and `BepInEx\config\heuryus.cusandbox.cfg`
(in each game where you installed it). If the game crashed during a sandbox,
launch it once more with CU Sandbox installed before removing it: that is when
your save is put back. Then you can delete
`%USERPROFILE%\AppData\LocalLow\Orsoniks\CUSandbox\` (see Your real run stays
safe).

## Checking the installation

Launch the game through Steam, enter a sandbox, then quit. Compare with your
folder:

```
Casualties Unknown\                          (game folder)
├── CasualtiesUnknown.exe                    (game)
├── CasualtiesUnknown_Data\                  (game)
├── MonoBleedingEdge\                        (game)
├── UnityCrashHandler64.exe                  (game)
├── UnityPlayer.dll                          (game)
├── .doorstop_version                        (BepInEx)
├── changelog.txt                            (BepInEx)
├── doorstop_config.ini                      (BepInEx)
├── winhttp.dll                              (BepInEx)
└── BepInEx\
    ├── LogOutput.log                        (BepInEx, created at launch)
    ├── cache\                               (BepInEx, created at launch)
    ├── config\
    │   ├── BepInEx.cfg                      (BepInEx, created at launch)
    │   └── heuryus.cusandbox.cfg            (CU Sandbox, created at launch)
    ├── core\                                (BepInEx, whole folder)
    │   ├── 0Harmony.dll, 0Harmony20.dll
    │   ├── BepInEx.dll, BepInEx.Harmony.dll, BepInEx.Preloader.dll
    │   ├── HarmonyXInterop.dll
    │   ├── Mono.Cecil.dll, Mono.Cecil.Mdb.dll, Mono.Cecil.Pdb.dll,
    │   │   Mono.Cecil.Rocks.dll
    │   ├── MonoMod.RuntimeDetour.dll, MonoMod.Utils.dll
    │   └── 0Harmony.xml, BepInEx.xml, BepInEx.Harmony.xml,
    │       BepInEx.Preloader.xml, MonoMod.RuntimeDetour.xml,
    │       MonoMod.Utils.xml
    └── plugins\
        └── CUSandbox\                       (CU Sandbox, whole folder)
            ├── CUSandbox.dll
            ├── LICENSE.txt, README.txt, README_FR.txt, README_ZH.txt
            └── Locales\
                ├── EN-heuryus.cusandbox.json
                ├── fr-FR-heuryus.cusandbox.json
                └── zh-CN-heuryus.cusandbox.json
```

Other mods add their own files next to these (for example a `Together` folder
in `plugins\`). The demo's folder (`Casualties Unknown Demo`) looks the same.

When you enter a sandbox, CU Sandbox also creates
`%USERPROFILE%\AppData\LocalLow\Orsoniks\CUSandbox\`, next to the game's save
folder (`...\Orsoniks\CasualtiesUnknown\`): the copy of your save is kept there
during the session.

## Usage

- **Start a sandbox from the main menu**: click the plush at the foot of the
  sleeping bag (hand-drawn by me). During some seasonal events the plush is
  hidden: a **Sandbox** text button is shown instead, above the version number.
- **Pick your character**: all three, including the two you unlock by
  playing. They stay locked in your real game.
- **Pick your place**: the **Room** (the tutorial room, as an empty test room)
  or a real layer from **1 to 9**, with its real structures.
- **Set the light** (Dark, Normal, Bright) and, in a real layer, choose which
  natural spawns are allowed: Creatures, Traps, Floor items, Traders,
  Modifiers, Radiation.
- **Spawn items, enemies and props** (containers, plants, traps, machines,
  minerals) from the **F3** menu, styled like the game's crafting menu. Click
  to place them, up to 60 m away. Aim at empty air and enemies drop to the
  ground below. If a spot does not work, a message tells you why ("Too far",
  "no ground below"…).
- **The Elder thornback** (the layer 5 boss) is in the Enemies tab: one at a
  time, on the layers, away from the edges of the world and from structures.
- **Liquids tab** of the F3 menu: hold a liquid container (canteen, bottle,
  barrel…), click a liquid, and the container is emptied then filled to the
  brim with it.
- **Practice in your own run** (full game 1.1.0): on the launch screen, pick
  one of your saves and play a copy of it in the sandbox, with its character,
  layer and inventory, right where you left off. Your real save is only read,
  never changed.
- **Player powers** (Player tab of the F3 menu): immortality, free flight (the
  game's own flight; hold Left Shift to fly 4× faster) and heal all. In flight,
  hits, traps and shots do not touch you; liquids, temperature and your body's
  condition still apply.
- **Every crafting recipe is unlocked** inside the sandbox.
- **Leave anytime without dying**: Quit from the pause menu, or Quit at the end
  of a layer. At the bottom of layer 9, Continue is refused ("Layer 9: bottom of
  the sandbox").
- **Languages**: English, French and Simplified Chinese, following the game's
  language.
- **In the demo**: the same plush, launch screen and F3 menu, limited to what
  the demo lets you meet: the Experiment only, the Room or layers **1 to 5**,
  and in the F3 menu the 282 items, 7 enemies (the Elder thornback included),
  the liquids and props of layers 1 to 5. Heal all works too. Practice in your
  own run is not available in the demo.
- **Endorsement reminder**: after a session, at most once a day, a small
  message suggests endorsing the mod on Nexus. The Nexus page opens only if you
  click; "Don't show again" turns it off for good.

## Your real run stays safe

- The sandbox never saves the game.
- Your save folder is copied when you enter and put back when you leave, even
  after Alt+F4 or a crash (it is then put back at the next launch). The copy is
  kept in `%USERPROFILE%\AppData\LocalLow\Orsoniks\CUSandbox\`.
- Practice in your own run loads a **copy** of the save you pick. The original
  is only read (checked before and after the copy) and never changed.
- **The full game and the demo share the same save folder**, settings and
  progression: a run in one can overwrite or delete a run of the other. That is how the
  game works, not CU Sandbox. The sandbox copy is shared too, so either game
  can put your save back. While one of them is open, the sandbox refuses to
  start in the other ("Close the other game").
- If you played a real run after a crash, before CU Sandbox could put your save
  back, the old copy is **not** put back over your newer game: it is set aside,
  and an orange notice at the top of the menu tells you where it is.
- Achievements are blocked in the sandbox, even with 'No Cheats' Bypasser
  installed.
- Your death count and your progression (deepest layer, endings, unlocked
  characters, tutorials) are never touched.
- Console commands used in the sandbox do not flag your real run. The few
  commands that save or erase progression are blocked ("… is blocked in the
  sandbox"), and so is skipping past layer 9.
- If a save protection cannot be set up (for example after a game update), the
  sandbox refuses to start instead of running unprotected.

## Spoiler warning

The launch screen says "Almost all game content": here is what that means.
The sandbox gives you all three characters (including the two you unlock by
playing), layers 1 to 9 even if you have never reached them, every crafting
recipe, and items and enemies from late in the game. If you have not explored
the game yet, it can spoil some discoveries. The biggest surprises stay safe:
nothing beyond layer 9 and none of the endings are available, and story items
are kept out of the menus. In the demo, nothing goes beyond what the demo itself
shows (layers 1 to 5).

## Compatibility

Tested with QoL Unknown, 'No Cheats' Bypasser and Item Spawner (Community
Update).

- **QoL Unknown**: its autosave keeps writing during the sandbox. CU Sandbox
  shows a short notice and puts your save back when the session ends.
- **Item Spawner**: its cheats are stored in its own settings and stay active
  in your real games. That comes from Item Spawner, not from CU Sandbox: turn
  them off before leaving.
- **Casualties Together**: you can keep it installed, but the full sandbox is
  solo only for now.
  - **Full game**: use Together's latest version (an older one is refused with
    "Casualties: Together is too old"). While Together is on, the sandbox only
    starts from a multiplayer lobby where you are alone, and there you get a
    flat test floor with the lobby's character, without the F3 menu. For the
    full sandbox, turn Together off (see Common problems).
  - **Demo**: Together 5.4.1 (the version for the demo) is accepted, but it
    must be **turned off** to use the sandbox.
  - **Practice in your own run** is solo only: turn Together off to use it
    (the button is greyed while Together is on).
  - Together's on/off setting is **shared by the two games**: turning it off in
    one turns it off in the other.
  - A real co-op sandbox is planned.

## Common problems

- **`heuryus.cusandbox.cfg` is missing** from `BepInEx\config\`:
  - no `BepInEx\config` folder at all: BepInEx does not start. Check that
    `winhttp.dll` is right next to `CasualtiesUnknown.exe` (not in a subfolder).
  - otherwise: check that the `CUSandbox` folder is directly in
    `BepInEx\plugins\` (not `BepInEx\plugins\CUSandbox\CUSandbox\`).
    `BepInEx\LogOutput.log` must contain `Loading [CU Sandbox 1.2.0.0]`.
- **No plush on the main menu**: look for the **Sandbox** text button above
  the version number (seasonal events hide the plush).
- **"In the demo, first disable Casualties: Together"**: Together is on in the
  demo. Turn it off as below; to turn it back on, use the **MP MOD** button.
  Remember that this setting is shared with the full game.
- **"Casualties: Together is too old for CU Sandbox"** (full game): update
  Together to its latest version.
- **"Close the other game (full or demo)"**: the full game and the demo are
  both open. Close one of them: they share your save.
- **An orange notice at the top of the menu**: an old copy of your save was set
  aside instead of being put back (usually after a crash followed by a real
  run). Your current game is kept. The notice gives the folder of the old copy:
  follow its instructions if you want it back, or delete that folder.
- **"Open an MP lobby first"**: Casualties Together is on. Either open a
  multiplayer lobby alone (flat test floor only, no F3 menu), or turn Together
  off for the full sandbox:
  1. in the main menu, open the settings and click **Deactivate Multiplayer
     Mod**: the game restarts without Together;
  2. play the sandbox;
  3. to turn Together back on, click the **MP MOD** button at the bottom left
     of the main menu (the game restarts).
- **"Practice in my run" is greyed**: Casualties Together is on. Turn it off
  as above. In the demo or in game version 1.0.2, practice is not available
  ("Practice needs the full game 1.1.0").
- **"Not multiplayer yet"** or **"Only the host can launch"**: there are other
  players in the lobby, or you joined someone else's lobby. The sandbox only
  starts when you host the lobby alone.
- **"Sandbox unavailable: a save protection is missing."**: the game has
  changed (often after a game update) and one of the protections could not be
  set up, so nothing is launched. The details are in `BepInEx\LogOutput.log`.
  Wait for a CU Sandbox update.
- **F3 does nothing**: the F3 menu only opens in a solo sandbox session. When
  something is in the way (pause, console, health panel, trade...), a message
  on screen says why: close it and press F3 again. If there is no message:
  - on a laptop, the F keys may need **Fn**: press **Fn + F3**;
  - an overlay (Discord, NVIDIA, AMD) can take F3 for itself: change its
    shortcut;
  - or pick another key with `OpenKey` in `BepInEx\config\heuryus.cusandbox.cfg`
    (see "Optional: settings").
- **The game crashed during a sandbox**: launch it again with CU Sandbox still
  installed. Your save is put back at launch. If you have both the full game
  and the demo, launch either one with CU Sandbox installed: they share the
  same copy.

## Known limitations

- **Flight is not a full god mode yet**: lava, acid, radiation and your body's
  condition still affect you.
- **Damage dealt directly by other mods** may still reach you while immortal
  or in flight.
- **Co-op**: see Compatibility. With Together on, the sandbox is a flat floor
  in a lobby where you are alone.
- **Spawning x5 right against a wall** (F3, Decor and Enemies) sometimes places
  4 out of 5, with a message: aim a little farther from the wall.
- **The Elder thornback** cannot be placed in the Room yet: it digs a big hole
  when it appears, and the Room is too small ("Try it on a layer").
- **Practice in your own run**: a save that contains items from a mod you have
  since removed may not load completely (the game opens its console). Put that
  mod back first.
- The **Sandbox** text button (shown only when the plush is hidden) may sit a
  little away from the version number.

## Planned next

- Co-op sandbox with Casualties Together
- Medical lab: start with the injury of your choice
- Full god mode
- The Elder thornback in the Room
- Change layer from the F3 menu
- A new launch screen with each layer's banner
- Layer modifiers and events
- NPC tab and modded items
- An optional anti-spoiler mode

## Optional: settings

Not needed to play. Edit `BepInEx\config\heuryus.cusandbox.cfg` with a text
editor while the game is closed.

| Section | Key | Default | Meaning |
|---|---|---|---|
| `[Menu]` | `OpenKey` | `F3` | Key that opens the spawn menu (solo sandbox only) |
| `[Reminder]` | `EndorsementReminder` | `true` | `false` = never show the endorsement reminder again ("Don't show again" does the same) |
| `[Reminder]` | `EndorsementLastShown` | (empty) | Date the reminder was last shown (at most once a day); filled in by the mod |

The `[Debug]` section (`VerboseLog`, `SimulerFiletManquant`, `SimulerDemo`) is
a development tool: leave it as it is.

## Translations

English and French are written by me. **The Simplified Chinese translation is
machine-made: native speakers are welcome to improve it.** New languages are
welcome too. All the mod's texts are in `BepInEx\plugins\CUSandbox\Locales\`,
one JSON file per language (for example `zh-CN-heuryus.cusandbox.json`): share
your file in a comment on the mod page or in an issue, and I will add it with
your name in the credits.

## Credits

- **Orsoniks**, for Casualties: Unknown. CU Sandbox is an unofficial fan mod.
- **BepInEx** and **HarmonyX**.
- The Casualties: Unknown modding community.
- Also by me: **CU Emotes**, an emote wheel to express yourself in Casualties:
  Unknown. Give it a look! https://www.nexusmods.com/scavprototype/mods/971

## About AI

Designed, tested and tuned by heuryus. The code is AI-generated (Claude, by
Anthropic), under my direction: I design the mod, make the decisions and test
every version in game, including crashes on purpose and runs with popular mods
installed. The plush on the main menu is hand-drawn
by me in Procreate: there are no AI-generated images. The Chinese translation
is machine-made: corrections are welcome (open an issue or leave a comment on
the mod page).

## Building from source

Requires the .NET SDK and the game installed. Then, in `mod\CUSandbox`:
`dotnet build -c Release`. If the game is not in the default Steam folder
(`C:\Program Files (x86)\Steam\steamapps\common\Casualties Unknown`), add
`-p:GameDir="<your game folder>"`. The game's DLLs are read from the game
folder at build time; none of them is included. The result is
`mod\CUSandbox\bin\Release\net48\CUSandbox.dll`; copy it into
`BepInEx\plugins\CUSandbox\` yourself.

## License

MIT © heuryus. See [LICENSE](LICENSE). The plush drawings are fan art
by heuryus of a Casualties: Unknown character. They are not covered by the MIT
license.

## Appendix: help with downloading BepInEx

### BepInEx 5.4.23.5

1. Open the official page of version 5.4.23.5:  
   https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5
2. Scroll down to the "Assets" section (click "Assets" if it is closed).
3. Click `BepInEx_win_x64_5.4.23.5.zip` to download it.  
   Direct link: https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip

Traps:

- "Source code (zip)" and "Source code (tar.gz)" are the source code, not the
  program: do not take them.
- `BepInEx_win_x86_...` is the 32-bit version: the game needs x64. The linux,
  macos and Patcher files are not for Windows either.
- The top of the releases page shows a newer version (5.4.23.6 or later):
  stay on 5.4.23.5, the version CU Sandbox was tested with.
- BepInEx 6 (6.0.0-pre, "Bleeding Edge" builds) does not work with this mod.
