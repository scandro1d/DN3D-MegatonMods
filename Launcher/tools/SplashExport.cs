// SplashExport.exe <names.h> <outDir> <gameName> <source>...
// Exports every full-screen tile (at least 300x180) a game shows, as the player sees it:
//   * sources are GRP files or folders, lowest priority first (later ones override
//     whole TILESnnn.ART / PALETTE.DAT files, as the engine does);
//   * if a folder's duke3d.def (and the defs it includes) maps the tile to a hi-res
//     image ("texture N { pal 0 { file ... } }" or "tilefromtexture N { file ... }"),
//     that image is exported instead.
// For each tile: <name>.png (as stored) and <name>_16x9_template.png (1920x1080, the
// image stretched to the 4:3 area the game shows it in, centred, transparent sides).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

static class SplashExport
{
    static Dictionary<string, Func<byte[]>> vfs = new Dictionary<string, Func<byte[]>>(StringComparer.OrdinalIgnoreCase);
    static Dictionary<int, string> hires = new Dictionary<int, string>();

    // Descriptions for the well-known full-screen tiles (others keep their names.h name).
    static readonly Dictionary<int, string> Descriptions = new Dictionary<int, string>
    {
        { 2492, "SPLASH 1 - 3D Realms logo (startup)" },
        { 2493, "SPLASH 2 - title screen (startup)" },
        { 3281, "loading screen" },
        { 2456, "menu background" },
        { 2445, "help screen (F1)" },
        { 3240, "level end - bonus screen" },
        { 3270, "ordering info" },
        { 3280, "story text background" },
        { 2500, "TEN network ad" },
    };

    static int Main(string[] args)
    {
        if (args.Length < 4) { Console.WriteLine("usage: SplashExport <names.h> <outDir> <gameName> <grp|dir>..."); return 1; }
        var names = new Dictionary<int, string>();
        foreach (Match m in Regex.Matches(File.ReadAllText(args[0]), @"#define\s+(\w+)\s+(\d+)"))
        {
            int n = int.Parse(m.Groups[2].Value);
            if (!names.ContainsKey(n)) names[n] = m.Groups[1].Value;
        }
        for (int i = 3; i < args.Length; i++)
        {
            if (Directory.Exists(args[i])) AddDir(args[i]); else AddGrp(args[i]);
        }

        var basePal = MakePal(vfs["PALETTE.DAT"](), 0);
        // LOOKUP.DAT: count, count x (palnum + 256-byte remap), then the extra base palettes
        // water, slime, title, 3D Realms, ending (768 bytes each). Some full-screen pictures
        // are shown with those instead of the normal palette.
        var screenPal = new Dictionary<int, Color[]>();
        if (vfs.ContainsKey("LOOKUP.DAT"))
        {
            byte[] lk = vfs["LOOKUP.DAT"]();
            int o = 1 + lk[0] * 257;
            if (lk.Length >= o + 5 * 768)
            {
                screenPal[2493] = MakePal(lk, o + 2 * 768); // BETASCREEN: title palette
                screenPal[2492] = MakePal(lk, o + 3 * 768); // DREALMS: 3D Realms palette
                screenPal[3260] = MakePal(lk, o + 4 * 768); // VICTORY1: ending palette
            }
        }

        string outDir = Path.Combine(args[1], args[2]);
        Directory.CreateDirectory(outDir);
        int count = 0;
        for (int file = 0; file < 100; file++)
        {
            string artName = string.Format("TILES{0:D3}.ART", file);
            if (!vfs.ContainsKey(artName)) continue;
            byte[] art = vfs[artName]();
            int start = BitConverter.ToInt32(art, 8), end = BitConverter.ToInt32(art, 12), cnt = end - start + 1;
            int xs = 16, ys = xs + 2 * cnt, data = ys + 2 * cnt + 4 * cnt;
            for (int t = 0; t < cnt; t++)
            {
                int w = BitConverter.ToInt16(art, xs + 2 * t), h = BitConverter.ToInt16(art, ys + 2 * t);
                int tile = start + t;
                if (data + (long)w * h > art.Length) break;
                // Full-screen pictures live in tiles 2400-3999 in Duke and its addons; outside
                // that range big tiles are walls, weapons, sprites and textures (Alien Armageddon).
                if (w >= 300 && h >= 180 && tile >= 2400 && tile < 4000)
                {
                    string desc;
                    if (!Descriptions.TryGetValue(tile, out desc)) desc = names.ContainsKey(tile) ? names[tile] : "screen";
                    string label = args[2] + " - " + tile + " " + desc;
                    Bitmap img;
                    bool isHires = hires.ContainsKey(tile) && File.Exists(hires[tile]);
                    if (isHires)
                    {
                        using (var tmp = new Bitmap(hires[tile])) img = new Bitmap(tmp);
                        label += " (hi-res)";
                    }
                    else
                    {
                        Color[] pal = screenPal.ContainsKey(tile) ? screenPal[tile] : basePal;
                        img = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                        for (int x = 0; x < w; x++)
                            for (int y = 0; y < h; y++)
                                img.SetPixel(x, y, pal[art[data + x * h + y]]);
                    }
                    using (img)
                    {
                        img.Save(Path.Combine(outDir, label + ".png"), ImageFormat.Png);
                        using (var tpl = new Bitmap(1920, 1080, PixelFormat.Format32bppArgb))
                        using (var g = Graphics.FromImage(tpl))
                        {
                            g.Clear(Color.Transparent);
                            g.InterpolationMode = isHires ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;
                            g.PixelOffsetMode = PixelOffsetMode.Half;
                            g.DrawImage(img, new Rectangle(240, 0, 1440, 1080), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel);
                            tpl.Save(Path.Combine(outDir, label + " - 16x9 template.png"), ImageFormat.Png);
                        }
                        Console.WriteLine("  " + label + "  " + img.Width + "x" + img.Height);
                    }
                    count++;
                }
                data += w * h;
            }
        }
        Console.WriteLine(args[2] + ": " + count + " screens");
        return 0;
    }

    static Color[] MakePal(byte[] d, int o)
    {
        var pal = new Color[256];
        for (int i = 0; i < 256; i++)
            pal[i] = Color.FromArgb(i == 255 ? 0 : 255, Math.Min(255, d[o + i * 3] * 255 / 63), Math.Min(255, d[o + i * 3 + 1] * 255 / 63), Math.Min(255, d[o + i * 3 + 2] * 255 / 63));
        return pal;
    }

    static void AddGrp(string path)
    {
        byte[] grp = File.ReadAllBytes(path);
        int n = BitConverter.ToInt32(grp, 12), off = 16 + 16 * n;
        for (int i = 0; i < n; i++)
        {
            string name = Encoding.ASCII.GetString(grp, 16 + 16 * i, 12).TrimEnd('\0');
            int size = BitConverter.ToInt32(grp, 16 + 16 * i + 12), o = off;
            vfs[name] = () => { var b = new byte[size]; Buffer.BlockCopy(grp, o, b, 0, size); return b; };
            off += size;
        }
    }

    static void AddDir(string dir)
    {
        foreach (var f in Directory.GetFiles(dir))
        {
            string p = f, name = Path.GetFileName(f);
            if (name.EndsWith(".art", StringComparison.OrdinalIgnoreCase) || name.Equals("PALETTE.DAT", StringComparison.OrdinalIgnoreCase)
                || name.Equals("LOOKUP.DAT", StringComparison.OrdinalIgnoreCase))
                vfs[name] = () => File.ReadAllBytes(p);
        }
        string def = Path.Combine(dir, "duke3d.def");
        if (File.Exists(def)) ReadDef(dir, def, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
    }

    static void ReadDef(string root, string path, HashSet<string> seen)
    {
        if (!File.Exists(path) || !seen.Add(Path.GetFullPath(path))) return;
        string text = File.ReadAllText(path);
        text = Regex.Replace(text, @"/\*.*?\*/", "", RegexOptions.Singleline);
        text = Regex.Replace(text, @"//[^\n]*", "");
        foreach (Match m in Regex.Matches(text, @"(?i)\binclude\s+""?([^""\s]+)""?"))
            ReadDef(root, Path.Combine(root, m.Groups[1].Value.Replace('/', '\\')), seen);
        foreach (Match m in Regex.Matches(text, @"(?i)\b(texture|tilefromtexture)\s+(\d+)\s*\{"))
        {
            int tile = int.Parse(m.Groups[2].Value);
            // body up to the matching closing brace
            int depth = 0, i = m.Index + m.Length - 1, endIdx = text.Length;
            for (; i < text.Length; i++)
            {
                if (text[i] == '{') depth++;
                else if (text[i] == '}' && --depth == 0) { endIdx = i; break; }
            }
            string body = text.Substring(m.Index, endIdx - m.Index);
            if (m.Groups[1].Value.ToLower() == "texture" && !Regex.IsMatch(body, @"(?i)\bpal\s+0\b")) continue;
            var fm = Regex.Match(body, @"(?i)\bfile\s+""([^""]+)""");
            if (fm.Success) hires[tile] = Path.Combine(root, fm.Groups[1].Value.Replace('/', '\\'));
        }
    }
}
