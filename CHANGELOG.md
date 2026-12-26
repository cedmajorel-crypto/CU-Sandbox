# Changelog

## 1.2 — Practice in your own run
- New: practice in your own run. Pick one of your saves and play a copy of it in the sandbox, right where you left off. Your real save is only read, never changed. (Full game 1.1.0 only.)
- New: Liquids tab in the spawn menu. Fill the container in your hand with any liquid. Requested by TimeSignMaid.
- New: Elder Thornback in the spawn menu, one at a time, on the layers (not enough room in the tutorial room yet).
- A small endorsement reminder after a session, at most once a day, with a "Don't show again" button.
- F3 now tells you why it can't open (menu, console, trade, cutscene...), instead of just a sound.
- Still works with the free demo.

## 1.1.1 — Compatible with game version 1.1.0
- Tested on game version 1.1.0: save slots, layers 1–9, decor, enemies, progress protection, and Casualties Together lobbies.
- Safer save protection with the new save slots: any unexpected new save file is treated as a doubt, set aside (never deleted) and reported.
- Elder Thornbacks no longer spawn (and dig holes) when Creatures are turned off.
- Still works with the free demo.

## 1.1.0

Demo support, and a stronger save protection.

- **Save protection rebuilt**:
  - the copy of your save now lives in `AppData\LocalLow\Orsoniks\CUSandbox\`, **shared by the full game and the demo** (the two games share the same save), so either game can put it back;
  - if you played a real run after a crash, before your save could be put back, the old copy is **not** put back over your newer game: it is set aside, and an orange notice at the top of the menu explains where it is;
  - the sandbox refuses to start while the other game (full or demo) is open.
- **Demo support** (Casualties: Unknown demo):
  - the same plush on the main menu and the same launch screen, with the Experiment and the Room or layers 1 to 5;
  - the F3 menu is limited to what the demo lets you meet: 282 items, 6 enemies, and the props of layers 1 to 5;
  - Heal all works in the demo too.
- **Casualties Together**:
  - full game: an older Together is now refused with a clear message ("Casualties: Together is too old"), instead of a generic one;
  - demo: Together 5.4.1 is accepted, but must be turned off to use the sandbox (a message tells you how).
- **Spawning x3 or x5**: a copy that would land inside rock is moved next to it; a message appears only if no room is found.
- The Chinese translation is machine-made: native speakers are welcome to improve it.

## 1.0.0

First public release, for the full game Casualties: Unknown 1.0.2 (the demo is not supported yet).

- **Sandbox button** on the main menu: a plush at the foot of the sleeping bag.
- **Launch screen**: character, place (the Room or real layers 1 to 9), light, and natural spawns (creatures, traps, floor items, traders, modifiers, radiation).
- **Spawn menu (F3)**, styled like the game's crafting panel:
  - Items: 291 items, with search and the 6 crafting filters;
  - Decor: containers, flora, traps, machines, minerals, placed with a click;
  - Enemies: 11 enemies, placed with a click, removable in one go;
  - Player: immortality, free flight, heal everything.
- **Your real game is protected**: the save is copied before the session and put back after it, even after a crash; achievements and progress are blocked during the session, and the cheat flag is reset when it ends. If one of these protections cannot be set, the sandbox refuses to start.
- English, French and Simplified Chinese.
