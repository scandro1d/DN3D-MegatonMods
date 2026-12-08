// DN3D-MegatonMods.exe launcher stub.
// The Builder appends a payload (patched EDuke32 + DUKE3D.GRP + mod folders + games.txt)
// to the end of this exe. On first run the payload is unpacked to
// %LOCALAPPDATA%\DN3D-MegatonMods\game-<build id> and EDuke32 starts straight into Duke Nukem 3D.
// "Mods" on the title menu lists the games; picking one makes EDuke32 write its index
// to a result file and quit, and this launcher restarts the engine into that game.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Duke Nukem 3D: Megaton Mods")]
[assembly: System.Reflection.AssemblyProduct("Duke Nukem 3D: Megaton Mods")]

static class Stub
{
    const string Title = "Duke Nukem 3D: Megaton Mods";
    const string TrailerMagic = "DNMPAYLD";
    const string PakMagic = "DNMPAK01";

    static string RootDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DN3D-MegatonMods"); } }
    // Each build unpacks into its own folder (game-<build id>), so files left over from an
    // older build can never be picked up; older folders are removed after a successful unpack.
    static string GameDir;

    class Game { public string Id, Name, Args; }

    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try
        {
            string self = Application.ExecutablePath;
            long payloadOffset;
            string buildId;
            using (var fs = new FileStream(self, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                payloadOffset = FindPayload(fs);
                if (payloadOffset < 0)
                {
                    MessageBox.Show("This launcher has no game data attached.\nCreate it with Builder.exe.", Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 1;
                }
                fs.Position = payloadOffset;
                var br = new BinaryReader(fs);
                if (Encoding.ASCII.GetString(br.ReadBytes(8)) != PakMagic) throw new InvalidDataException("Corrupt game data.");
                buildId = br.ReadString();
            }

            GameDir = Path.Combine(RootDir, "game-" + buildId);
            string idFile = Path.Combine(GameDir, "build.id");
            bool upToDate = File.Exists(idFile) && File.ReadAllText(idFile).Trim() == buildId
                            && File.Exists(Path.Combine(GameDir, "eduke32.exe"));
            if (!upToDate)
            {
                if (!ExtractWithProgress(self, payloadOffset, buildId)) return 1;
                RemoveOldBuilds();
            }

            Run(args);
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not start Duke Nukem 3D:\n\n" + ex.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    // Trailer: [int64 payloadOffset][8 bytes magic] at the very end of the file.
    static long FindPayload(FileStream fs)
    {
        if (fs.Length < 16) return -1;
        fs.Position = fs.Length - 16;
        var br = new BinaryReader(fs);
        long off = br.ReadInt64();
        string magic = Encoding.ASCII.GetString(br.ReadBytes(8));
        if (magic != TrailerMagic || off <= 0 || off >= fs.Length) return -1;
        return off;
    }

    static bool ExtractWithProgress(string self, long payloadOffset, string buildId)
    {
        var form = new Form
        {
            Text = Title,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterScreen,
            ClientSize = new Size(460, 90),
            MaximizeBox = false,
            MinimizeBox = false,
            ControlBox = false,
            Icon = Icon.ExtractAssociatedIcon(self),
        };
        var label = new Label { Text = "Preparing game files (first run only)...", Left = 12, Top = 14, Width = 436, AutoEllipsis = true };
        var bar = new ProgressBar { Left = 12, Top = 44, Width = 436, Height = 22, Minimum = 0, Maximum = 1000 };
        form.Controls.Add(label);
        form.Controls.Add(bar);

        Exception error = null;
        form.Shown += delegate
        {
            var t = new Thread(() =>
            {
                try
                {
                    int last = -1;
                    Extract(self, payloadOffset, buildId, (frac, name) =>
                    {
                        int v = Math.Max(0, Math.Min(1000, (int)(frac * 1000)));
                        if (v == last) return;
                        last = v;
                        form.BeginInvoke((Action)(() =>
                        {
                            bar.Value = v;
                            label.Text = "Preparing game files (first run only): " + name;
                        }));
                    });
                }
                catch (Exception ex) { error = ex; }
                form.BeginInvoke((Action)(() => form.Close()));
            });
            t.IsBackground = true;
            t.Start();
        };
        Application.Run(form);

        if (error != null)
        {
            MessageBox.Show("Failed to unpack game files:\n\n" + error.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
        return true;
    }

    // Pak: magic, string buildId, int32 count, then per file: string relPath, int64 size, bytes.
    static void Extract(string self, long payloadOffset, string buildId, Action<double, string> progress)
    {
        if (Directory.Exists(GameDir)) Directory.Delete(GameDir, true);
        Directory.CreateDirectory(GameDir);

        using (var fs = new FileStream(self, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
        {
            fs.Position = payloadOffset;
            var br = new BinaryReader(fs);
            br.ReadBytes(8);
            br.ReadString();
            int count = br.ReadInt32();
            long total = fs.Length - payloadOffset;
            var buf = new byte[1 << 20];
            for (int i = 0; i < count; i++)
            {
                string rel = br.ReadString();
                long size = br.ReadInt64();
                if (rel.Contains("..") || Path.IsPathRooted(rel)) throw new InvalidDataException("Bad path in game data: " + rel);
                string dest = Path.Combine(GameDir, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                using (var outFs = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
                {
                    long left = size;
                    while (left > 0)
                    {
                        int n = fs.Read(buf, 0, (int)Math.Min(buf.Length, left));
                        if (n <= 0) throw new EndOfStreamException("Game data is truncated.");
                        outFs.Write(buf, 0, n);
                        left -= n;
                    }
                }
                progress((double)(fs.Position - payloadOffset) / total, rel);
            }
        }
        File.WriteAllText(Path.Combine(GameDir, "build.id"), buildId);
    }

    // Best effort: an older folder still in use (another copy running) is left for next time.
    static void RemoveOldBuilds()
    {
        foreach (var d in Directory.GetDirectories(RootDir, "game*"))
        {
            if (string.Equals(Path.GetFullPath(d).TrimEnd('\\'), Path.GetFullPath(GameDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) continue;
            try { Directory.Delete(d, true); } catch { }
        }
    }

    static List<Game> LoadGames()
    {
        var games = new List<Game>();
        foreach (var l in File.ReadAllLines(Path.Combine(GameDir, "games.txt")))
        {
            var p = l.Split(new[] { '|' }, 3);
            if (p.Length == 3) games.Add(new Game { Id = p[0].Trim(), Name = p[1].Trim(), Args = p[2].Trim() });
        }
        if (games.Count == 0) throw new InvalidDataException("games.txt is empty.");
        return games;
    }

    static string Q(string s) { return "\"" + s + "\""; }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int cmd);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);

    // The engine is started from this background process, so Windows would keep its
    // fullscreen window behind the taskbar and other windows. The previous engine
    // instance granted foreground rights on exit (AllowSetForegroundWindow); pass them on
    // and put the new game window in front once it exists.
    static void BringToFront(Process p)
    {
        try { AllowSetForegroundWindow(p.Id); } catch { }
        var sw = Stopwatch.StartNew();
        IntPtr last = IntPtr.Zero;
        while (sw.ElapsedMilliseconds < 20000 && !p.HasExited)
        {
            p.Refresh();
            IntPtr h = p.MainWindowHandle;
            if (h != IntPtr.Zero && h != last)
            {
                // The engine may recreate its window when it switches to fullscreen; follow it.
                if (IsIconic(h)) ShowWindow(h, 9 /* SW_RESTORE */);
                SetForegroundWindow(h);
                last = h;
            }
            Thread.Sleep(250);
        }
    }

    // First start of a game: fullscreen at the desktop resolution (EDuke32 defaults to a window).
    static void SeedConfig(string dataDir)
    {
        string cfg = Path.Combine(dataDir, "eduke32.cfg");
        if (File.Exists(cfg)) return;
        var screen = Screen.PrimaryScreen.Bounds;
        File.WriteAllText(cfg,
            "[Screen Setup]\r\n" +
            "ScreenMode = 1\r\n" +
            "ScreenWidth = " + screen.Width + "\r\n" +
            "ScreenHeight = " + screen.Height + "\r\n" +
            "ScreenBPP = 32\r\n");
    }

    // Shared settings: whatever you change in one game's menus applies to all of them.
    // The last game to exit leaves its eduke32.cfg and settings.cfg in RootDir\shared; before
    // a game starts, settings.cfg (key binds, volume, mouse, graphics, HUD... all console
    // variables) is copied in, and the shared sections of eduke32.cfg (screen mode, mouse and
    // controller buttons, player name) are merged into the game's own eduke32.cfg, which keeps
    // its game-specific [Setup]/[Misc]/[Updates] entries. The engine writes and reads game
    // functions by their standard Duke names, so mods that rename them (AA, Duke Forces) share
    // bindings by function slot.
    static string SharedDir { get { return Path.Combine(RootDir, "shared"); } }
    static readonly string[] SharedSections = { "Screen Setup", "Controls", "Comm Setup" };
    static readonly string[] PerGameKeys = { "RTSName" };

    static void CaptureShared(string dataDir)
    {
        try
        {
            Directory.CreateDirectory(SharedDir);
            foreach (var f in new[] { "eduke32.cfg", "settings.cfg" })
            {
                string src = Path.Combine(dataDir, f);
                if (File.Exists(src)) File.Copy(src, Path.Combine(SharedDir, f), true);
            }
        }
        catch { }
    }

    static void ApplyShared(string dataDir)
    {
        try
        {
            string sharedCfg = Path.Combine(SharedDir, "eduke32.cfg");
            string sharedSettings = Path.Combine(SharedDir, "settings.cfg");
            if (File.Exists(sharedSettings)) File.Copy(sharedSettings, Path.Combine(dataDir, "settings.cfg"), true);
            if (!File.Exists(sharedCfg)) return;

            string cfg = Path.Combine(dataDir, "eduke32.cfg");
            var mine = File.Exists(cfg) ? new List<string>(File.ReadAllLines(cfg)) : new List<string>();
            string section = null;
            foreach (var raw in File.ReadAllLines(sharedCfg))
            {
                string line = raw.Trim();
                if (line.StartsWith("[") && line.EndsWith("]")) { section = line.Substring(1, line.Length - 2); continue; }
                if (section == null || Array.IndexOf(SharedSections, section) < 0) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0 || line.StartsWith(";")) continue;
                string key = line.Substring(0, eq).Trim();
                if (Array.IndexOf(PerGameKeys, key) >= 0) continue;
                SetIniValue(mine, section, key, raw);
            }
            File.WriteAllLines(cfg, mine.ToArray());
        }
        catch { }
    }

    // Replaces "key = ..." in [section] with line, adding the line (and section) if missing.
    static void SetIniValue(List<string> lines, string section, string key, string line)
    {
        int start = -1, end = lines.Count;
        for (int i = 0; i < lines.Count; i++)
        {
            string t = lines[i].Trim();
            if (!(t.StartsWith("[") && t.EndsWith("]"))) continue;
            if (start >= 0) { end = i; break; }
            if (string.Equals(t.Substring(1, t.Length - 2), section, StringComparison.OrdinalIgnoreCase)) start = i;
        }
        if (start < 0)
        {
            lines.Add("[" + section + "]");
            lines.Add(line);
            return;
        }
        int last = start;
        for (int i = start + 1; i < end; i++)
        {
            string t = lines[i].Trim();
            if (t.Length == 0 || t.StartsWith(";")) continue;
            last = i;
            int eq = t.IndexOf('=');
            if (eq > 0 && string.Equals(t.Substring(0, eq).Trim(), key, StringComparison.OrdinalIgnoreCase)) { lines[i] = line; return; }
        }
        lines.Insert(last + 1, line);
    }

    static void Run(string[] extraArgs)
    {
        var games = LoadGames();

        // The list the engine shows under "Mods" on the title menu.
        string menuFile = Path.Combine(RootDir, "megaton-menu.txt");
        var titles = new StringBuilder();
        foreach (var g in games) titles.AppendLine(g.Name);
        File.WriteAllText(menuFile, titles.ToString());
        string resultFile = Path.Combine(RootDir, "megaton-result.txt");

        string engine = Path.Combine(GameDir, "eduke32.exe");
        string baseDir = Path.Combine(GameDir, "duke3d");
        int current = 0;
        bool first = true;
        while (true)
        {
            Game game = games[current];
            // Settings, saves and logs for each game live in their own folder (EDuke32 writes to its working directory).
            string dataDir = Path.Combine(Path.Combine(RootDir, "data"), game.Id);
            Directory.CreateDirectory(dataDir);
            // First run with shared settings: start from Duke Nukem 3D's.
            string duke3dData = Path.Combine(Path.Combine(RootDir, "data"), "duke3d");
            if (!Directory.Exists(SharedDir) && File.Exists(Path.Combine(duke3dData, "eduke32.cfg")))
                CaptureShared(duke3dData);
            SeedConfig(dataDir);
            ApplyShared(dataDir);
            if (File.Exists(resultFile)) File.Delete(resultFile);

            var sb = new StringBuilder("-usecwd -nosetup ");
            sb.Append(game.Args.Replace("{BASE}", baseDir).Replace("{MOD}", Path.Combine(Path.Combine(GameDir, "mods"), game.Id)));
            if (first) foreach (var a in extraArgs) sb.Append(' ').Append(Q(a));
            first = false;

            var psi = new ProcessStartInfo(engine, sb.ToString())
            {
                WorkingDirectory = dataDir,
                UseShellExecute = false,
            };
            psi.EnvironmentVariables["MEGATON_MENU"] = menuFile;
            psi.EnvironmentVariables["MEGATON_RESULT"] = resultFile;
            psi.EnvironmentVariables["MEGATON_CURRENT"] = current.ToString();
            using (var p = Process.Start(psi))
            {
                BringToFront(p);
                p.WaitForExit();
            }
            CaptureShared(dataDir);

            // No result file = the player quit the game.
            if (!File.Exists(resultFile)) return;
            int next;
            string text = File.ReadAllText(resultFile).Trim();
            File.Delete(resultFile);
            if (!int.TryParse(text, out next) || next < 0 || next >= games.Count) return;
            current = next;
        }
    }
}
