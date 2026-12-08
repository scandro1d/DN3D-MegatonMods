// ExtractTile.exe <DUKE3D.GRP> <outDir> <tile> [tile...]
// Saves Build-engine tiles from a GRP as PNG (game palette, index 255 = transparent),
// plus a 4x nearest-neighbour copy that is easier to edit.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

static class ExtractTile
{
    static int Main(string[] args)
    {
        if (args.Length < 3) { Console.WriteLine("usage: ExtractTile <grp> <outDir> <tile>..."); return 1; }
        byte[] grp = File.ReadAllBytes(args[0]);
        var files = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);
        int n = BitConverter.ToInt32(grp, 12), off = 16 + 16 * n;
        for (int i = 0; i < n; i++)
        {
            string name = Encoding.ASCII.GetString(grp, 16 + 16 * i, 12).TrimEnd('\0');
            int size = BitConverter.ToInt32(grp, 16 + 16 * i + 12);
            files[name] = new[] { off, size };
            off += size;
        }

        int palOff = files["PALETTE.DAT"][0];
        var pal = new Color[256];
        for (int i = 0; i < 256; i++)
            pal[i] = Color.FromArgb(i == 255 ? 0 : 255, grp[palOff + i * 3] * 255 / 63, grp[palOff + i * 3 + 1] * 255 / 63, grp[palOff + i * 3 + 2] * 255 / 63);

        Directory.CreateDirectory(args[1]);
        for (int a = 2; a < args.Length; a++)
        {
            int tile = int.Parse(args[a]);
            string art = string.Format("TILES{0:D3}.ART", tile / 256);
            int o = files[art][0];
            int start = BitConverter.ToInt32(grp, o + 8), end = BitConverter.ToInt32(grp, o + 12), cnt = end - start + 1;
            int xs = o + 16, ys = xs + 2 * cnt, data = ys + 2 * cnt + 4 * cnt;
            for (int t = start; t < tile; t++)
                data += BitConverter.ToInt16(grp, xs + 2 * (t - start)) * BitConverter.ToInt16(grp, ys + 2 * (t - start));
            int w = BitConverter.ToInt16(grp, xs + 2 * (tile - start)), h = BitConverter.ToInt16(grp, ys + 2 * (tile - start));
            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                for (int x = 0; x < w; x++)          // ART pixels are stored column by column
                    for (int y = 0; y < h; y++)
                        bmp.SetPixel(x, y, pal[grp[data + x * h + y]]);
                bmp.Save(Path.Combine(args[1], "tile" + tile + ".png"), ImageFormat.Png);
                using (var big = new Bitmap(w * 4, h * 4, PixelFormat.Format32bppArgb))
                using (var g = Graphics.FromImage(big))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    g.DrawImage(bmp, 0, 0, w * 4, h * 4);
                    big.Save(Path.Combine(args[1], "tile" + tile + "_4x.png"), ImageFormat.Png);
                }
            }
            Console.WriteLine("tile " + tile + ": " + w + "x" + h);
        }
        return 0;
    }
}
