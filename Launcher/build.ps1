# Builds dist\Builder.exe.
# 1. Compiles the patched EDuke32 (..\eduke32-src, patch in engine-patch\) unless -SkipEngine.
# 2. Packs eduke32.exe into the launcher stub's payload and builds Builder.exe.
param(
  [string]$EngineSrc = "$PSScriptRoot\..\eduke32-src",
  [switch]$SkipEngine
)
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$obj = "$PSScriptRoot\obj"; $dist = "$PSScriptRoot\dist"; $assets = "$PSScriptRoot\assets"
New-Item -ItemType Directory -Force $obj, $dist | Out-Null
Add-Type -AssemblyName System.Drawing, System.IO.Compression, System.IO.Compression.FileSystem

# 0. Engine: EDuke32 with the "Mods" title-menu entry.
if (-not $SkipEngine) {
  $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
  $msbuild = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
  if (-not $msbuild) { throw "MSBuild not found (install Visual Studio Build Tools with the C++ workload)." }
  $winDir = (Resolve-Path "$EngineSrc\platform\Windows").Path + '\'
  & $msbuild "$winDir\eduke32.vcxproj" -p:Configuration=Release -p:Platform=x64 "-p:SolutionDir=$winDir" -m -v:minimal -nologo
  if ($LASTEXITCODE) { throw "EDuke32 compile failed" }
}
$engineExe = "$EngineSrc\eduke32.exe"
if (-not (Test-Path $engineExe)) { throw "eduke32.exe not found in $EngineSrc (build the engine first)" }
# The patched engine contains the MEGATON_MENU environment variable name.
$bytes = [System.IO.File]::ReadAllBytes($engineExe)
if ([System.Text.Encoding]::ASCII.GetString($bytes).IndexOf('MEGATON_MENU') -lt 0) { throw "$engineExe does not contain the Mods menu patch" }

# 1. Icons: multi-size .ico (PNG-compressed entries) from a square PNG.
function New-Icon([string]$png, [string]$ico) {
  $src = [System.Drawing.Image]::FromFile($png)
  try {
    $sizes = 256, 128, 64, 48, 32, 24, 16
    $blobs = foreach ($s in $sizes) {
      $bmp = New-Object System.Drawing.Bitmap $s, $s
      $g = [System.Drawing.Graphics]::FromImage($bmp)
      $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'
      $g.DrawImage($src, 0, 0, $s, $s); $g.Dispose()
      $ms = New-Object System.IO.MemoryStream
      $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
      , $ms.ToArray()
    }
    $out = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter $out
    $bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
      $s = $sizes[$i]; $d = if ($s -ge 256) { 0 } else { $s }
      $bw.Write([byte]$d); $bw.Write([byte]$d); $bw.Write([byte]0); $bw.Write([byte]0)
      $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$blobs[$i].Length); $bw.Write([uint32]$offset)
      $offset += $blobs[$i].Length
    }
    foreach ($b in $blobs) { $bw.Write($b) }
    [System.IO.File]::WriteAllBytes($ico, $out.ToArray())
  } finally { $src.Dispose() }
}
foreach ($n in 'duke', 'builder') {
  if (-not (Test-Path "$assets\$n.ico") -or (Get-Item "$assets\$n.png").LastWriteTime -gt (Get-Item "$assets\$n.ico").LastWriteTime) {
    New-Icon "$assets\$n.png" "$assets\$n.ico"
  }
}

# 2. Engine zip: eduke32.exe (+ controller mappings).
$stage = "$obj\engine"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory $stage | Out-Null
Copy-Item $engineExe $stage
# App-local Visual C++ runtime so the game runs without the VC++ redistributable installed.
$crt = Get-ChildItem "${env:ProgramFiles(x86)}\Microsoft Visual Studio\*\*\VC\Redist\MSVC\*\x64\Microsoft.VC14*.CRT" -Directory -ErrorAction SilentlyContinue |
  Sort-Object FullName -Descending | Select-Object -First 1
if (-not $crt) { throw "Visual C++ runtime DLLs (VC\Redist\MSVC\...\x64\Microsoft.VC14x.CRT) not found" }
foreach ($dll in 'msvcp140.dll', 'vcruntime140.dll', 'vcruntime140_1.dll') { Copy-Item (Join-Path $crt.FullName $dll) $stage }
foreach ($extra in "$EngineSrc\package\common\gamecontrollerdb.txt", "$EngineSrc\gamecontrollerdb.txt") {
  if (Test-Path $extra) { Copy-Item $extra $stage; break }
}
if (Test-Path "$obj\engine.zip") { Remove-Item "$obj\engine.zip" }
[System.IO.Compression.ZipFile]::CreateFromDirectory($stage, "$obj\engine.zip", 'Optimal', $false)

# 2b. Logos replacing the green "ATOMIC" stamp, per game. Fully transparent
#     pixels get the colour of the nearest visible pixel so texture filtering in the
#     engine does not bleed the hidden background colour into the edges.
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class LogoPrep {
  // aspect = width/height of the tile the logo replaces; the engine stretches a texture
  // to fill the tile exactly, so the logo is centred on a transparent canvas of that shape.
  public static void Run(string src, string dst, double aspect) {
    using (var img = new Bitmap(src))
    using (var bmp = new Bitmap(
        (double)img.Width / img.Height > aspect ? img.Width : (int)Math.Round(img.Height * aspect),
        (double)img.Width / img.Height > aspect ? (int)Math.Round(img.Width / aspect) : img.Height,
        PixelFormat.Format32bppArgb)) {
      using (var g0 = Graphics.FromImage(bmp)) {
        g0.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
        g0.DrawImage(img, new Rectangle((bmp.Width - img.Width) / 2, (bmp.Height - img.Height) / 2, img.Width, img.Height),
                     0, 0, img.Width, img.Height, GraphicsUnit.Pixel);
      }
      int w = bmp.Width, h = bmp.Height;
      var bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
      var px = new int[w * h]; Marshal.Copy(bd.Scan0, px, 0, px.Length);
      // Pixels to recolour: fully transparent ones, plus magenta/pink background colour
      // that leaked into anti-aliased edges (none of the logos use pink in their art).
      // Their colour is taken from the nearest good pixel; their own alpha is kept.
      var done = new bool[w * h];
      for (int i = 0; i < px.Length; i++) {
        int a = (px[i] >> 24) & 255, r = (px[i] >> 16) & 255, gg = (px[i] >> 8) & 255, bb = px[i] & 255;
        bool pink = r > 180 && gg < 110 && bb > 140 && r - gg > 100;
        done[i] = a != 0 && !pink;
      }
      for (int pass = 0; pass < 16; pass++) {
        var next = (bool[])done.Clone(); bool changed = false;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
          int i = y * w + x; if (done[i]) continue;
          for (int k = 0; k < 4; k++) {
            int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
            if (nx < 0 || ny < 0 || nx >= w || ny >= h || !done[ny * w + nx]) continue;
            px[i] = (px[i] & unchecked((int)0xFF000000)) | (px[ny * w + nx] & 0x00FFFFFF); next[i] = true; changed = true; break;
          }
        }
        done = next; if (!changed) break;
      }
      for (int i = 0; i < px.Length; i++) if (!done[i]) px[i] = (px[i] & unchecked((int)0xFF000000)) | 0x00404020;
      Marshal.Copy(px, 0, bd.Scan0, px.Length); bmp.UnlockBits(bd);
      // On screen the stamp is ~700 px wide even at 3440x1440; a huge texture only
      // makes the engine stall while it uploads/caches it the first time.
      int tw = Math.Min(w, 1024), th = (int)Math.Round((double)h * tw / w);
      using (var small = new Bitmap(tw, th, PixelFormat.Format32bppArgb))
      using (var g = Graphics.FromImage(small)) {
        g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
        using (var ia = new ImageAttributes()) {
          ia.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
          g.DrawImage(bmp, new Rectangle(0, 0, tw, th), 0, 0, w, h, GraphicsUnit.Pixel, ia);
        }
        small.Save(dst, ImageFormat.Png);
      }
    }
  }
}
"@
# assets\logos\<game id>.png -> logo_<id>_2503.png (menu stamp, 95x47) and
# logo_<id>_2502.png (title-screen stamp, 119x66). The Builder packs whichever exist.
New-Item -ItemType Directory -Force "$obj\logos" | Out-Null
Remove-Item "$obj\logos\*" -ErrorAction SilentlyContinue
$logoRes = @()
foreach ($png in Get-ChildItem "$assets\logos\*.png") {
  foreach ($tile in @(@(2503, (95.0 / 47)), @(2502, (119.0 / 66)))) {
    $name = "logo_$($png.BaseName)_$($tile[0]).png"
    [LogoPrep]::Run($png.FullName, "$obj\logos\$name", $tile[1])
    $logoRes += "/resource:$obj\logos\$name,$name"
  }
}
# 16:9 splash screens: assets\splash\<game id>_<tile>.png, embedded as-is (1920x1080).
foreach ($png in Get-ChildItem "$assets\splash\*.png" -ErrorAction SilentlyContinue) {
  $logoRes += "/resource:$($png.FullName),splash_$($png.Name)"
}

# 3. Launcher stub (duke icon) -> embedded into the builder.
& $csc /nologo /target:winexe /optimize+ /platform:anycpu "/win32icon:$assets\duke.ico" `
  "/out:$obj\stub.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "$PSScriptRoot\src\Stub.cs"
if ($LASTEXITCODE) { throw "stub compile failed" }

# 4. Builder (builder icon) with stub + engine embedded.
& $csc /nologo /target:winexe /optimize+ /platform:anycpu "/win32icon:$assets\builder.ico" `
  "/out:$dist\Builder.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll `
  /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
  "/resource:$obj\stub.exe,stub.exe" "/resource:$obj\engine.zip,engine.zip" @logoRes `
  "$PSScriptRoot\src\Builder.cs"
if ($LASTEXITCODE) { throw "builder compile failed" }
Copy-Item "$dist\Builder.exe" "$PSScriptRoot\..\Builder.exe" -Force
Write-Host "Built $dist\Builder.exe (copied next to the game folders)"
