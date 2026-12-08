// BuildGame.exe <folder>
// Runs Builder.exe's build without its window: <folder> must contain Builder.exe,
// DN3D-Atomic\ATOMINST\DUKE3D.GRP and the mod folders; writes <folder>\DN3D-MegatonMods.exe.
using System; using System.Collections; using System.Collections.Generic; using System.ComponentModel; using System.IO; using System.Reflection;
static class BuildGame {
    static int Main(string[] a) {
        string R = a.Length > 0 ? Path.GetFullPath(a[0]) : Environment.CurrentDirectory;
        var asm = Assembly.LoadFile(Path.Combine(R, "Builder.exe"));
        var t = asm.GetType("BuilderForm"); var mt = asm.GetType("ModDef");
        var bf = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public;
        var mods = (Array)t.GetField("Mods", bf).GetValue(null);
        var kvT = typeof(KeyValuePair<,>).MakeGenericType(mt, typeof(string));
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(kvT));
        foreach (var m in mods) {
            string dir = Path.Combine(R, (string)mt.GetField("Id").GetValue(m));
            if (Directory.Exists(dir)) list.Add(Activator.CreateInstance(kvT, m, dir));
        }
        var w = new BackgroundWorker { WorkerReportsProgress = true };
        var sw = System.Diagnostics.Stopwatch.StartNew();
        t.GetMethod("Build", bf).Invoke(null, new object[] { Path.Combine(R, "DN3D-Atomic\\ATOMINST\\DUKE3D.GRP"), list, Path.Combine(R, "DN3D-MegatonMods.exe"), w });
        Console.WriteLine("built DN3D-MegatonMods.exe with " + list.Count + " mods in " + sw.Elapsed.TotalSeconds.ToString("0.0") + "s");
        return 0;
    }
}
