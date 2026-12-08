Duke Nukem 3D: Megaton Mods Builder
===================================

Turns Duke Nukem 3D Atomic Edition plus your mods into a single DN3D-MegatonMods.exe
(EDuke32 engine included) that opens straight into Duke Nukem 3D.

1. Run Builder.exe.
2. Choose the Duke Nukem 3D Atomic Edition folder (DUKE3D.GRP is found anywhere inside it,
   e.g. DN3D-Atomic\ATOMINST). Mod folders that sit next to Builder.exe or next to the game
   folder are filled in automatically; "Find mods in folder..." fills them from any folder.
3. Untick any mod you want to leave out, then click "Build DN3D-MegatonMods.exe".

In game: the title menu has a "Mods" entry (under New Game) listing
  Duke Nukem 3D, Alien Armageddon, Duke Forces, Duke It Out In D.C., Life's a Beach,
  Nuclear Winter.
Picking one restarts the engine straight into that game (takes a second or two); the game
you are in is greyed out. Use "Mods" again to switch back. "Quit" exits completely.

Mod folders and what they need:
  alienarmageddon  AA.grp + alien_armageddon.grpinfo  (standalone, needs 64-bit EDuke32)
  dukeforces       GAME.CON etc.                       (uses DUKE3D.GRP)
  dukeitoutindc    DUKEDC.grp                          (EDuke32 addon 1)
  nuclearwinter    NWINTER.GRP + NW*.CON               (EDuke32 addon 2)
  lifesabeach      VACATION.grp                        (EDuke32 addon 3)
Executables, .bat/.ini/.ssi setup files, a mod's own eduke32.cfg and AA's screenshots
folder are not packed.

The first launch of each new build unpacks everything to a fresh folder,
%LOCALAPPDATA%\DN3D-MegatonMods\game-<build id> (about 1.6 GB), and removes older builds' folders.
Each game keeps its own settings and saves in %LOCALAPPDATA%\DN3D-MegatonMods\data\<mod>.
Games start fullscreen at desktop resolution (change it in Options > Display).

Shared settings: what you change in one game's menus applies to all of them. When a game
exits, the launcher copies its eduke32.cfg and settings.cfg to %LOCALAPPDATA%\DN3D-MegatonMods\
shared; before a game starts, settings.cfg (key bindings, volume, mouse, graphics, HUD...) is
copied in and the [Screen Setup], [Controls] and [Comm Setup] sections of eduke32.cfg are merged
into the game's own file (which keeps [Setup], [Misc], [Updates] and RTSName). The first time,
the shared copy starts from Duke Nukem 3D's settings. Mods that rename controls (Alien
Armageddon, Duke Forces) share bindings by control slot: the engine patch saves controls under
their standard Duke names and translates them to the game's own names when loading, so e.g.
Quick Kick in Duke Nukem 3D is KICK in Alien Armageddon. Saves stay per game.

How the Mods menu works: the engine is EDuke32 r10673 built from source with the patch in
engine-patch\megaton-menu.patch (source\duke3d\src\menus.cpp / menus.h). The launcher passes
the game list in MEGATON_MENU, the running game in MEGATON_CURRENT and a result file in
MEGATON_RESULT; choosing a game writes its index there and quits, and the launcher (which
waits in the background) starts the engine again with that game's arguments.

Logos: the green "ATOMIC" stamp (menu tile 2503, title-screen tile 2502) is replaced per game
by assets\logos\<game id>.png: duke3d (Megaton Mods), dukeitoutindc, lifesabeach, nuclearwinter.
build.ps1 centres each logo on a transparent canvas of the tile's shape (so it is not
stretched), recolours transparent pixels and pink background bleed at the edges, scales to
1024 px wide and embeds the results. The Builder packs them into each game's own folder as
megaton\<id>_<tile>.png plus megaton_<id>.def, loaded only for that game via -mh.
To change or add one, put a PNG with a transparent background in assets\logos named after the
game id and run build.ps1 -SkipEngine, then rebuild DN3D-MegatonMods.exe with Builder.exe.
Launcher\tools\ExtractTile.exe exports original tiles from DUKE3D.GRP as PNG.

16:9 splash screens: assets\splash\<game id>_<tile>.png (1920x1080). Full-screen pictures are
drawn centred at their tile size (320x200 units, shown at 4:3), so megaton_<id>.def resizes the
tile to 427x200 (16:9) with "dummytile" and maps the picture onto it. With the game option
"stretch backgrounds" on, they are stretched to the full screen width instead.
Logos and splash screens use "nocompress nodownsize" (full quality, no slow first load).
Launcher\tools\SplashExport.exe exports each game's full-screen tiles with 16:9 templates.
Launcher\tools\BuildGame.exe <folder> rebuilds DN3D-MegatonMods.exe without opening Builder.exe.

Rebuilding Builder.exe: run build.ps1. It compiles ..\eduke32-src (Visual Studio Build Tools
with the C++ workload, x64 Release), then builds the launcher stub and Builder.exe and copies
Builder.exe next to the game folders. Use -SkipEngine to reuse an already compiled eduke32.exe.
