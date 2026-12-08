<p align="center"><img src="docs/logo.png" alt="Duke Nukem 3D: Megaton Mods" width="800"></p>

# DN3D-MegatonMods

**Duke Nukem 3D: Megaton Mods** packs Duke Nukem 3D: Atomic Edition and five classic add-ons and mods into a single Windows executable. It opens straight into Duke Nukem 3D, and a **Mods** entry on the title menu switches between games without leaving fullscreen:

| Game | Type |
|---|---|
| Duke Nukem 3D: Atomic Edition | Base game |
| Alien Armageddon | EDuke32 total conversion |
| Duke Forces | EDuke32 total conversion |
| Duke It Out In D.C. | 1997 official add-on |
| Duke Caribbean: Life's a Beach | 1997 official add-on |
| Duke: Nuclear Winter | 1997 official add-on |

No game data is included in this repository. You need your own copy of Duke Nukem 3D: Atomic Edition (`DUKE3D.GRP`) and of each mod.

## Screenshots

<p align="center">
  <img src="docs/screenshots/mods-menu.webp" alt="The Select A Game menu" width="800"><br>
  <em>The Mods menu on the title screen</em>
</p>

<p align="center">
  <img src="docs/screenshots/duke3d-gameplay.png" alt="Duke Nukem 3D gameplay" width="400">
  <img src="docs/screenshots/alien-armageddon.png" alt="Alien Armageddon character select" width="400"><br>
  <em>Duke Nukem 3D in 16:9 · Alien Armageddon</em>
</p>

## Features

- **One executable.** `Builder.exe` packs a patched 64-bit EDuke32, your `DUKE3D.GRP` and your mod folders into `DN3D-MegatonMods.exe`. On first launch it unpacks to `%LOCALAPPDATA%\DN3D-MegatonMods`, and each new build unpacks into a fresh folder.
- **Mods menu.** A "Mods" entry under New Game lists every game. Choosing one restarts the engine straight into that game. The launcher hands foreground focus to the new game, so it comes up in exclusive fullscreen.
- **Shared settings.** Screen mode, controls, key bindings, sound, graphics and HUD options carry across all games. Each game keeps its own saves. Mods that rename controls (Alien Armageddon, Duke Forces) share bindings by control slot, because the patched engine stores controls under their standard Duke names.
- **Custom logos.** Each game's green "ATOMIC" stamp is replaced with its own logo: Megaton Mods for Duke Nukem 3D, plus D.C., Life's a Beach and Nuclear Winter.
- **16:9 screens.** Title, loading, bonus, menu and ending screens are redrawn at 16:9 and shown full quality.

## Using it

1. Download or build `Builder.exe`.
2. Run it and choose your **Duke Nukem 3D: Atomic Edition** folder. `DUKE3D.GRP` is found anywhere inside it, for example `DN3D-Atomic\ATOMINST`.
3. Point it at your mod folders. Folders next to `Builder.exe` are filled in automatically when they use these names:

   | Folder | Must contain |
   |---|---|
   | `alienarmageddon` | `AA.grp`, `alien_armageddon.grpinfo` |
   | `dukeforces` | `GAME.CON` and the mod files |
   | `dukeitoutindc` | `DUKEDC.grp` |
   | `lifesabeach` | `VACATION.grp` |
   | `nuclearwinter` | `NWINTER.GRP`, `NW*.CON` |

4. Click **Build DN3D-MegatonMods.exe**, then run the result.

## Building from source

Requirements: Windows 10/11 x64 and **Visual Studio 2022 Build Tools** with the *Desktop development with C++* workload. The launcher compiles with the .NET Framework 4 C# compiler that ships with Windows.

```powershell
cd Launcher
.\build.ps1              # builds EDuke32 (x64 Release), the launcher stub and Builder.exe
.\build.ps1 -SkipEngine  # reuse an already built eduke32-src\eduke32.exe
```

`build.ps1` copies `Builder.exe` to the repository root. To build the helper tools:

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /out:Launcher\tools\SplashExport.exe /r:System.Drawing.dll Launcher\tools\SplashExport.cs
```

The same command builds `ExtractTile.cs` and `BuildGame.cs`.

### Repository layout

| Path | Contents |
|---|---|
| `Launcher/src/Builder.cs` | Builder UI and packer: game data, mods, logos, 16:9 screens, per-game `.def` files |
| `Launcher/src/Stub.cs` | `DN3D-MegatonMods.exe` launcher: unpacking, game switching, foreground handoff, shared settings |
| `Launcher/build.ps1` | Builds the engine, stub and Builder; prepares logos; embeds assets |
| `Launcher/assets/` | Icons, per-game logos (`logos/<game>.png`) and 16:9 screens (`splash/<game>_<tile>.png`) |
| `Launcher/tools/` | `SplashExport` (exports each game's full-screen tiles with 16:9 templates), `ExtractTile`, `BuildGame` (headless rebuild) |
| `Launcher/engine-patch/` | The engine changes as a patch against EDuke32 r10673 (`0baaeaab`) |
| `eduke32-src/` | EDuke32 source at r10673 with the patch applied |

See [`Launcher/README.txt`](Launcher/README.txt) for how logos, splash screens, the Mods menu and shared settings work.

### Engine changes

These are in `eduke32-src/source/duke3d/src`:

- **`menus.cpp` / `menus.h`:** the "Mods" title-menu entry and "Select A Game" menu. The launcher passes the game list and current game in `MEGATON_MENU` and `MEGATON_CURRENT`. Choosing a game writes its index to `MEGATON_RESULT`, grants foreground rights and quits.
- **`config.cpp` / `config.h` / `osdcmds.cpp`:** controls are saved under their standard Duke names and translated to each game's own names when bound, so settings can be shared between games.

## Credits

**Duke Nukem 3D: Atomic Edition**
- © 1996 3D Realms Entertainment (Apogee Software). Duke Nukem is a trademark of Gearbox Software.
- Build engine by Ken Silverman.

**EDuke32**
- By Richard "TerminX" Gobeille, Evan "Hendricks266" Ramos and the EDuke32 contributors, based on JFDuke3D by Jonathon Fowler.
- https://www.eduke32.com · source: https://voidpoint.io/terminx/eduke32
- Licensed under the GNU GPL v2 and the BUILD engine license (see `eduke32-src/package/common`).

**Alien Armageddon** (including the *Hail to the King, Baby!* episode)
- Dan "Danukem" Gaskill: code, story and direction.
- sebabdukeboss20: art, art direction and cinematics.
- Level design: CK3D, MC84, elandy, Forge, Anton Z, JBlade, William Gee, Merlijn & Maarten Van Oostrum, Jolteon and Mickey C.
- Music: juvenite, MC84 and elandy.
- Voice acting: Eddie Teach, AliCatGamer, Major Tom, Batsuey and Never Forgotten.
- Additional work and testing: NUKEMDAVE, ULTRA64, Cernex, Doom64hunter, Geedra and Dr. Shotgun.
- Full credits are in the mod's `AA Credits.docx`.

**Duke Forces**
- An EDuke32 total conversion (version 2.10, 2019). Full credits are shown in the game's own credits screen.

**Duke It Out In D.C.**
- © 1997 Sunstorm Interactive, published by WizardWorks.

**Duke Caribbean: Life's a Beach**
- © 1997 Sunstorm Interactive, published by WizardWorks.

**Duke: Nuclear Winter**
- © 1997 Simply Silly Software, published by WizardWorks.

All game and mod content belongs to its respective authors. This project contains no game data. The logos and 16:9 screens in `Launcher/assets` are modified versions of artwork from these games and mods, included for use with legitimately owned copies.

## License

- The launcher, Builder and tools (`Launcher/`) are released under the [MIT License](LICENSE).
- `eduke32-src/` (including the Megaton Mods patch) remains under the EDuke32 licenses: GNU GPL v2 and the BUILD license.
