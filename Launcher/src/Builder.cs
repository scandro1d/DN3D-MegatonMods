// Builder.exe: choose the Duke Nukem 3D Atomic Edition folder and the mod folders and
// produce a single DN3D-MegatonMods.exe that boots straight into Duke Nukem 3D.
// The launcher stub and the patched EDuke32 engine (with a "Mods" entry on the
// title menu) are embedded in this exe as resources.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("DN3D Megaton Mods Builder")]
[assembly: AssemblyProduct("DN3D Megaton Mods Builder")]

class ModDef
{
    public string Id, Title, KeyFile, Args;
    public bool NeedsBase;
    public string[] SkipDirs;
    public ModDef(string id, string title, string keyFile, bool needsBase, string args, params string[] skipDirs)
    { Id = id; Title = title; KeyFile = keyFile; NeedsBase = needsBase; Args = args; SkipDirs = skipDirs; }
}

class BuilderForm : Form
{
    // Launch arguments use {BASE} (folder with DUKE3D.GRP) and {MOD} (the mod's folder).
    // -addon 1/2/3 = EDuke32's built-in support for Duke It Out In D.C. / Nuclear Winter / Life's a Beach.
    static readonly ModDef[] Mods =
    {
        new ModDef("alienarmageddon", "Alien Armageddon", "alien_armageddon.grpinfo", false, "-j \"{MOD}\" -gamegrp AA.grp", "screenshots"),
        new ModDef("dukeforces", "Duke Forces", "GAME.CON", true, "-j \"{BASE}\" -j \"{MOD}\" -gamegrp DUKE3D.GRP"),
        new ModDef("dukeitoutindc", "Duke It Out In D.C.", "DUKEDC.grp", true, "-j \"{BASE}\" -j \"{MOD}\" -addon 1"),
        new ModDef("lifesabeach", "Life's a Beach", "VACATION.grp", true, "-j \"{BASE}\" -j \"{MOD}\" -addon 3"),
        new ModDef("nuclearwinter", "Nuclear Winter", "NWINTER.GRP", true, "-j \"{BASE}\" -j \"{MOD}\" -addon 2"),
    };
    // Files never copied from mod folders: DOS/Windows executables, setup files, old configs, logs.
    static readonly string[] SkipExt = { ".exe", ".dll", ".bat", ".ssi", ".ini", ".log", ".pif", ".com" };

    TextBox gameBox, outBox;
    TextBox[] modBoxes = new TextBox[Mods.Length];
    CheckBox[] modChecks = new CheckBox[Mods.Length];
    Button buildBtn;
    ProgressBar bar;
    Label status;

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new BuilderForm());
    }

    BuilderForm()
    {
        Text = "Duke Nukem 3D: Megaton Mods Builder";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9f);
        AutoScaleMode = AutoScaleMode.Font;

        int y = 14;
        Controls.Add(new Label { Text = "Duke Nukem 3D Atomic Edition folder (contains DUKE3D.GRP):", Left = 12, Top = y, Width = 600 });
        gameBox = new TextBox { Left = 12, Top = y + 20, Width = 506 };
        Controls.Add(gameBox);
        AddBrowse(gameBox, y + 19, true);
        y += 58;

        var scanBtn = new Button { Text = "Find mods in folder...", Left = 12, Top = y, Width = 160, Height = 26 };
        scanBtn.Click += delegate
        {
            using (var dlg = new FolderBrowserDialog { Description = "Choose the folder that contains the mod folders (alienarmageddon, dukeforces, ...)." })
                if (dlg.ShowDialog(this) == DialogResult.OK) FillFrom(dlg.SelectedPath, true);
        };
        Controls.Add(scanBtn);
        Controls.Add(new Label { Text = "Mods (unticked or empty ones are left out):", Left = 182, Top = y + 5, Width = 420 });
        y += 34;

        for (int i = 0; i < Mods.Length; i++)
        {
            modChecks[i] = new CheckBox { Text = Mods[i].Title, Left = 12, Top = y + 2, Width = 150, Checked = true };
            modBoxes[i] = new TextBox { Left = 166, Top = y, Width = 352 };
            Controls.Add(modChecks[i]);
            Controls.Add(modBoxes[i]);
            AddBrowse(modBoxes[i], y - 1, true);
            y += 30;
        }
        y += 8;

        Controls.Add(new Label { Text = "Output exe:", Left = 12, Top = y, Width = 600 });
        outBox = new TextBox { Left = 12, Top = y + 20, Width = 506 };
        Controls.Add(outBox);
        AddBrowse(outBox, y + 19, false);
        y += 58;

        buildBtn = new Button { Text = "Build DN3D-MegatonMods.exe", Left = 12, Top = y, Width = 210, Height = 30 };
        buildBtn.Click += delegate { StartBuild(); };
        Controls.Add(buildBtn);
        bar = new ProgressBar { Left = 232, Top = y + 4, Width = 376, Height = 22, Maximum = 1000 };
        Controls.Add(bar);
        status = new Label { Left = 12, Top = y + 40, Width = 596, Height = 36, Text = "Choose your folders, then click Build." };
        Controls.Add(status);
        ClientSize = new Size(620, y + 82);

        outBox.Text = Path.Combine(Application.StartupPath, "DN3D-MegatonMods.exe");
        // Pre-fill anything that sits next to Builder.exe (or one folder up).
        FillFrom(Application.StartupPath, false);
        FillFrom(Path.GetDirectoryName(Application.StartupPath.TrimEnd('\\')) ?? Application.StartupPath, false);
        gameBox.TextChanged += delegate
        {
            try { if (Directory.Exists(gameBox.Text)) FillFrom(Path.GetDirectoryName(gameBox.Text.TrimEnd('\\')), false); } catch { }
        };
    }

    void AddBrowse(TextBox tb, int top, bool folder)
    {
        var btn = new Button { Text = "Browse...", Left = 526, Top = top, Width = 82, Height = 25 };
        btn.Click += delegate
        {
            if (folder)
            {
                using (var dlg = new FolderBrowserDialog())
                {
                    if (Directory.Exists(tb.Text)) dlg.SelectedPath = tb.Text;
                    if (dlg.ShowDialog(this) == DialogResult.OK) tb.Text = dlg.SelectedPath;
                }
            }
            else
            {
                using (var dlg = new SaveFileDialog { FileName = "DN3D-MegatonMods.exe", Filter = "Executable|*.exe" })
                {
                    try { dlg.InitialDirectory = Path.GetDirectoryName(tb.Text); } catch { }
                    if (dlg.ShowDialog(this) == DialogResult.OK) tb.Text = dlg.FileName;
                }
            }
        };
        Controls.Add(btn);
    }

    // Fill empty boxes (or all boxes when overwrite) from folders inside dir.
    void FillFrom(string dir, bool overwrite)
    {
        try
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            if (gameBox.Text.Length == 0 || overwrite)
            {
                foreach (var name in new[] { "DN3D-Atomic", "Duke Nukem 3D", "DUKE3D" })
                {
                    string d = Path.Combine(dir, name);
                    if (FindBaseGrp(d) != null) { if (gameBox.Text.Length == 0 || overwrite) gameBox.Text = d; break; }
                }
            }
            for (int i = 0; i < Mods.Length; i++)
            {
                if (modBoxes[i].Text.Length > 0 && !overwrite) continue;
                string d = Path.Combine(dir, Mods[i].Id);
                if (IsModFolder(Mods[i], d)) modBoxes[i].Text = d;
            }
        }
        catch { }
    }

    static bool IsModFolder(ModDef m, string dir)
    {
        return Directory.Exists(dir) && File.Exists(Path.Combine(dir, m.KeyFile));
    }

    // DUKE3D.GRP anywhere inside the game folder (the Atomic CD keeps it in ATOMINST).
    static string FindBaseGrp(string dir)
    {
        if (!Directory.Exists(dir)) return null;
        string direct = Path.Combine(dir, "DUKE3D.GRP");
        if (File.Exists(direct)) return direct;
        try
        {
            foreach (var f in Directory.GetFiles(dir, "DUKE3D.GRP", SearchOption.AllDirectories)) return f;
        }
        catch { }
        return null;
    }

    void StartBuild()
    {
        string game = gameBox.Text.Trim(), outPath = outBox.Text.Trim();
        string grp = FindBaseGrp(game);
        if (grp == null) { Fail("DUKE3D.GRP was not found in the Duke Nukem 3D folder."); return; }
        if (new FileInfo(grp).Length < 40000000)
        {
            Fail("That DUKE3D.GRP is too small to be the Atomic Edition (shareware or v1.3D?).");
            return;
        }
        var chosen = new List<KeyValuePair<ModDef, string>>();
        for (int i = 0; i < Mods.Length; i++)
        {
            string d = modBoxes[i].Text.Trim();
            if (!modChecks[i].Checked || d.Length == 0) continue;
            if (!IsModFolder(Mods[i], d)) { Fail(Mods[i].Title + ": " + Mods[i].KeyFile + " was not found in that folder."); return; }
            chosen.Add(new KeyValuePair<ModDef, string>(Mods[i], d));
        }
        if (outPath.Length == 0) { Fail("Choose where to save the exe."); return; }
        if (!outPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) outPath += ".exe";

        buildBtn.Enabled = false;
        status.ForeColor = SystemColors.ControlText;
        var worker = new BackgroundWorker { WorkerReportsProgress = true };
        worker.DoWork += (s, e) => Build(grp, chosen, outPath, worker);
        worker.ProgressChanged += (s, e) => { bar.Value = e.ProgressPercentage; status.Text = (string)e.UserState; };
        worker.RunWorkerCompleted += (s, e) =>
        {
            buildBtn.Enabled = true;
            if (e.Error != null) { bar.Value = 0; Fail("Build failed: " + e.Error.Message); return; }
            bar.Value = 1000;
            status.ForeColor = SystemColors.ControlText;
            status.Text = "Done: " + outPath;
            MessageBox.Show(this, "Created " + outPath + "\n\nDouble-click it to play. The mods are under \"Mods\" on the title menu.",
                Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        };
        worker.RunWorkerAsync();
    }

    void Fail(string msg) { status.ForeColor = Color.DarkRed; status.Text = msg; }

    class Entry { public string Name; public long Size; public Func<Stream> Open; }

    static void Build(string grp, List<KeyValuePair<ModDef, string>> mods, string outPath, BackgroundWorker worker)
    {
        var asm = Assembly.GetExecutingAssembly();
        var entries = new List<Entry>();

        using (var engineStream = asm.GetManifestResourceStream("engine.zip"))
        using (var zip = new ZipArchive(engineStream, ZipArchiveMode.Read))
        using (var stub = asm.GetManifestResourceStream("stub.exe"))
        {
            foreach (var ze in zip.Entries)
            {
                if (ze.FullName.EndsWith("/")) continue;
                var z = ze;
                entries.Add(new Entry { Name = z.FullName.Replace('/', '\\'), Size = z.Length, Open = () => z.Open() });
            }

            // Base game: only the GRP and the RTS (remote ridicule) file are needed.
            AddFile(entries, grp, "duke3d\\DUKE3D.GRP");
            string grpDir = Path.GetDirectoryName(grp);
            string rts = Path.Combine(grpDir, "DUKE.RTS");
            if (File.Exists(rts)) AddFile(entries, rts, "duke3d\\DUKE.RTS");

            // games.txt: id|title|engine arguments
            var games = new StringBuilder();
            games.AppendLine("duke3d|Duke Nukem 3D|-j \"{BASE}\" -gamegrp DUKE3D.GRP" + AddLogo(entries, asm, "duke3d", "duke3d"));
            foreach (var kv in mods)
            {
                ModDef m = kv.Key;
                AddFolder(entries, kv.Value, "mods\\" + m.Id, m.SkipDirs);
                games.AppendLine(m.Id + "|" + m.Title + "|" + m.Args + AddLogo(entries, asm, m.Id, "mods\\" + m.Id));
            }
            byte[] gamesBytes = Encoding.UTF8.GetBytes(games.ToString());
            entries.Add(new Entry { Name = "games.txt", Size = gamesBytes.Length, Open = () => new MemoryStream(gamesBytes) });

            long total = 0;
            foreach (var en in entries) total += en.Size;

            string tmp = outPath + ".tmp";
            using (var outFs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
            {
                stub.CopyTo(outFs);
                long payloadOffset = outFs.Position;
                var bw = new BinaryWriter(outFs);
                bw.Write(Encoding.ASCII.GetBytes("DNMPAK01"));
                bw.Write(Guid.NewGuid().ToString("N"));
                bw.Write(entries.Count);
                long done = 0;
                int lastPct = -1;
                var buf = new byte[1 << 20];
                foreach (var en in entries)
                {
                    bw.Write(en.Name);
                    bw.Write(en.Size);
                    bw.Flush();
                    using (var src = en.Open())
                    {
                        long left = en.Size;
                        while (left > 0)
                        {
                            int n = src.Read(buf, 0, (int)Math.Min(buf.Length, left));
                            if (n <= 0) throw new EndOfStreamException("Unexpected end of " + en.Name);
                            outFs.Write(buf, 0, n);
                            left -= n;
                            done += n;
                        }
                    }
                    int pct = (int)(done * 1000 / Math.Max(1, total));
                    if (pct != lastPct) { worker.ReportProgress(pct, "Packing " + en.Name); lastPct = pct; }
                }
                bw.Write(payloadOffset);
                bw.Write(Encoding.ASCII.GetBytes("DNMPAYLD"));
                bw.Flush();
            }
            if (File.Exists(outPath)) File.Delete(outPath);
            File.Move(tmp, outPath);
        }
    }

    // Custom logo in place of the green "ATOMIC" stamp (menu: tile 2503, title screen:
    // tile 2502), if build.ps1 embedded one for this game. Files are named per game so the
    // base game's and an addon's (both on the search path) never shadow each other.
    // Returns the extra engine argument that loads it, or "".
    // Screens a mod's scripts draw from other tiles as well. Alien Armageddon's
    // EVENT_GETMENUTILE swaps the menu background (2456) for 10233 (wide screens) or
    // 10234 in OpenGL mode, so the same picture goes on those too.
    static readonly Dictionary<string, int[]> SplashAliases = new Dictionary<string, int[]>
    {
        { "alienarmageddon_2456", new[] { 10233, 10234 } },
    };

    static string AddLogo(List<Entry> entries, Assembly asm, string id, string folder)
    {
        var def = new StringBuilder("// DN3D Megaton Mods: custom logo and 16:9 splash screens\r\n");
        bool any = false;
        foreach (int tile in new[] { 2503, 2502 })
        {
            byte[] png;
            using (var s = asm.GetManifestResourceStream("logo_" + id + "_" + tile + ".png"))
            {
                if (s == null) continue;
                using (var ms = new MemoryStream()) { s.CopyTo(ms); png = ms.ToArray(); }
            }
            string file = "megaton/" + id + "_" + tile + ".png";
            entries.Add(new Entry { Name = folder + "\\" + file.Replace('/', '\\'), Size = png.Length, Open = () => new MemoryStream(png) });
            def.Append("texture " + tile + " { pal 0 { file \"" + file + "\" nocompress nodownsize } }\r\n");
            any = true;
        }

        // 16:9 splash screens (resources "splash_<id>_<tile>.png"). Full-screen pictures are
        // drawn centred at their tile size in 320x200 units shown at 4:3, so the tile is
        // resized to 427x200 (16:9) and the picture mapped onto it.
        string prefix = "splash_" + id + "_";
        foreach (string res in asm.GetManifestResourceNames())
        {
            if (!res.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !res.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
            int tile;
            if (!int.TryParse(res.Substring(prefix.Length, res.Length - prefix.Length - 4), out tile)) continue;
            byte[] png;
            using (var s = asm.GetManifestResourceStream(res))
            using (var ms = new MemoryStream()) { s.CopyTo(ms); png = ms.ToArray(); }
            string file = "megaton/" + id + "_splash_" + tile + ".png";
            entries.Add(new Entry { Name = folder + "\\" + file.Replace('/', '\\'), Size = png.Length, Open = () => new MemoryStream(png) });
            var tiles = new List<int> { tile };
            int[] extra;
            if (SplashAliases.TryGetValue(id + "_" + tile, out extra)) tiles.AddRange(extra);
            foreach (int t in tiles)
            {
                def.Append("dummytile " + t + " 427 200\r\n");
                def.Append("texture " + t + " { pal 0 { file \"" + file + "\" nocompress nodownsize } }\r\n");
            }
            any = true;
        }
        if (!any) return "";
        byte[] defBytes = Encoding.ASCII.GetBytes(def.ToString());
        string defName = "megaton_" + id + ".def";
        entries.Add(new Entry { Name = folder + "\\" + defName, Size = defBytes.Length, Open = () => new MemoryStream(defBytes) });
        return " -mh " + defName;
    }

    static void AddFolder(List<Entry> entries, string dir, string prefix, string[] skipDirs)
    {
        string root = Path.GetFullPath(dir).TrimEnd('\\');
        foreach (var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
        {
            string rel = f.Substring(root.Length + 1);
            string ext = Path.GetExtension(f).ToLowerInvariant();
            if (Array.IndexOf(SkipExt, ext) >= 0) continue;
            if (string.Equals(rel, "eduke32.cfg", StringComparison.OrdinalIgnoreCase)) continue; // the mod's own settings
            string top = rel.Contains("\\") ? rel.Substring(0, rel.IndexOf('\\')) : null;
            bool skip = false;
            if (top != null) foreach (var s in skipDirs) if (string.Equals(top, s, StringComparison.OrdinalIgnoreCase)) skip = true;
            if (skip) continue;
            AddFile(entries, f, prefix + "\\" + rel);
        }
    }

    static void AddFile(List<Entry> entries, string path, string name)
    {
        string p = path;
        entries.Add(new Entry { Name = name, Size = new FileInfo(p).Length, Open = () => File.OpenRead(p) });
    }
}
