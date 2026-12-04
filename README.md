# Dark Matter Deviants

A 2D pixel-art tower-defense strategy game in C# (.NET 8 + MonoGame DesktopGL), built from the design PDFs and sprite sheets.
Hold the ancient gate against three fronts, evolve the Town Hall I-IX, break a boss every tenth wave and chase the score.

## Play
- **Install:** run `dist\DarkMatterDeviants_Setup_1.0.0.exe` (no admin needed, no .NET install needed).
- **Portable:** run `dist\DarkMatterDeviants\DarkMatterDeviants.exe`.

| Key | Action |
|---|---|
| 1-5 / click slot | pick a unit, then click a bronze build block (Shift keeps building) |
| Q / E | aim a hero spell, click to cast |
| Space | call the next wave (early bonus; mid-wave costs 50 energy) |
| U | upgrades & Town Hall evolution |
| Tab / P | game speed 1x-3x / pause time |
| Click unit, then S / M / T | sell / move / cycle target mode |
| Esc | cancel, close, pause menu |
| F11 / Alt+Enter | fullscreen. F1 debug overlay. F12 screenshot |

Settings, profile (best score per hero) and the between-wave run save live in `%APPDATA%\DarkMatterDeviants`.

## Build
```
.\build.ps1              # self-contained publish + Inno Setup installer into dist\
.\build.ps1 -NoInstaller # portable folder only
```
Requires the .NET 8 SDK and Inno Setup 6 (`winget install JRSoftware.InnoSetup`).

Headless tools (dev plan C18):
```
DarkMatterDeviants.exe --sim all 40 3 1   # bot plays 3 runs per hero to wave 40 on Normal -> sim_results.csv
DarkMatterDeviants.exe --sim maps         # ASCII dump of generated maps
DarkMatterDeviants.exe --sim savetest     # save / load round trip
```



!(<img width="1920" height="1080" alt="image" src="https://github.com/user-attachments/assets/4b507137-cabf-4b84-97d3-2e513d9fb31c" />
)


## Layout
- `Core/` game root (640x360 16:9 canvas, integer scaling), assets, pixel font, input, settings
- `Audio/` procedural synthesiser: 3 atmospheric music loops + ~35 SFX generated at boot (no audio files)
- `Data/GameData.cs` every tuning number (units, enemies, bosses, spells, Town Hall, upgrades)
- `Sim/` pure game logic: map generator, waves director, enemy AI, bosses, combat, hero, economy, save
- `Scenes/` boot, menu, options, hero select, loading, gameplay (+HUD), game over, codex
- `Content/` the 1x sprite PNGs; `Content/units/` the 20 unit sprites cut from the hero-select sheet

## What changed from the PDFs (and why)
- **16:9 big-tile grid:** 32x18 tiles at 640x360 (instead of 20x12 in a 316x188 window); lanes are 2 tiles wide.
- **Random symmetric maps:** generated per run, mirror-symmetric; the bottom lane forks around a central island
  (a single centred lane cannot bend twice and stay symmetric). ~48-60 build blocks instead of 36 for the larger map.
- **Mana:** spells cost up to 120 but the design said "100+ max mana", so base max mana is 130.
- **Plasma:** +1 per clean wave could not pay for 20-70 plasma upgrades; now 5 + wave/2 per clean wave (+streak bonus).
- **Scrap:** large minions only appear at wave 7 but Town Hall III (wave 6) costs 40 scrap; waves now pay 5 scrap and Scrap Ghouls drop scrap.
- **Relics:** "4-6 per boss" contradicted "exactly enough for the next evolution"; bosses now pay 4 / 8 / 12 (+2 per cycle).
- **Boss HP:** scales 1.6x per cycle only (not also by the per-wave multiplier); values tuned with the headless runner.
- **Upgrade caps:** 1 + stage/2, +1 at stage VIII, capped at the 5 pips the cards can show.
- **Corruption:** deeper depths make enemies actually tougher (+10% HP, +4% speed per tier), not only darker.
- **Downed units** stand back up after 8 s at half HP; **blockers brace** against passing bosses ("tests the elites").
