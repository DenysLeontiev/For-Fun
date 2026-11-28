using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

// Game of Life .exe benchmark.
// Usage: dotnet run -c Release -- [--duration <sec>] [--runs <n>] [--warmup <sec>] [--csv <file>] [--plots <dir>] [--no-plots] [--exe name=path ...]
// After the benchmarks finish, SVG plots are written to <dir> (default: "plots" next to the CSV, or in the cwd).
// Each run launches the exe, samples it while it runs for --duration seconds, closes it, and records metrics.

var opts = Options.Parse(args);
var root = FindRoot();

var targets = opts.Exes.Count > 0 ? opts.Exes : new List<Target>
{
    new("C",       Path.Combine(root, "C", "main.exe")),
    new("C#",      Path.Combine(root, "C-Sharp", "publish", "C-Sharp.exe")),
    new("Odin",    Path.Combine(root, "Odin", "Odin.exe")),
    new("PureC",   Path.Combine(root, "PureC", "GameOfLife_pure.exe")),
};

Console.WriteLine($"Duration: {opts.Duration}s/run, runs: {opts.Runs}, cores: {Environment.ProcessorCount}");
Console.WriteLine("Note: games may go fullscreen; don't touch mouse/keyboard during the benchmark.\n");

var results = new List<RunResult>();
foreach (var t in targets)
{
    if (!File.Exists(t.Path)) { Console.WriteLine($"[skip] {t.Name}: not found: {t.Path}"); continue; }
    for (int i = 1; i <= opts.Runs; i++)
    {
        Console.Write($"[{t.Name}] run {i}/{opts.Runs} ... ");
        var r = Runner.Run(t, i, opts);
        if (r == null) { Console.WriteLine("failed"); continue; }
        results.Add(r);
        Console.WriteLine($"cpu {r.CpuUtilPct:F1}%  peakWS {r.PeakWorkingSetMB:F1} MB");
    }
}

Report.Print(results);
if (opts.CsvPath != null) { Report.WriteCsv(results, opts.CsvPath); Console.WriteLine($"\nCSV written: {opts.CsvPath}"); }
if (results.Count > 0 && !opts.NoPlots)
{
    var plotDir = opts.PlotsDir ?? Path.Combine(opts.CsvPath != null ? Path.GetDirectoryName(Path.GetFullPath(opts.CsvPath))! : Directory.GetCurrentDirectory(), "plots");
    Plots.Write(results, plotDir);
}

static string FindRoot()
{
    // Walk up from the exe/cwd until a folder containing "C" and "Odin" siblings is found.
    foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
    {
        var d = new DirectoryInfo(start);
        while (d != null)
        {
            if (Directory.Exists(Path.Combine(d.FullName, "Odin")) && Directory.Exists(Path.Combine(d.FullName, "PureC")))
                return d.FullName;
            d = d.Parent;
        }
    }
    return Directory.GetCurrentDirectory();
}

record Target(string Name, string Path);

record RunResult(
    string Name, int Run,
    double StartupMs,        // launch -> main window visible
    double WallSec,          // total wall-clock from start to exit
    double CpuTimeSec,       // user + kernel
    double UserSec, double KernelSec,
    double CpuUtilPct,       // CpuTime / (Wall * cores) * 100  (100% = all cores)
    double CpuUtilCorePct,   // CpuTime / Wall * 100            (100% = one core)
    double AvgWorkingSetMB, double PeakWorkingSetMB,
    double PeakPrivateMB, double PeakVirtualMB,
    double DiskReadMB, double DiskWriteMB, long DiskReadOps, long DiskWriteOps);

class Options
{
    public double Duration = 10, Warmup = 0;
    public int Runs = 3;
    public string? CsvPath, PlotsDir;
    public bool NoPlots;
    public List<Target> Exes = new();

    public static Options Parse(string[] a)
    {
        var o = new Options();
        for (int i = 0; i < a.Length; i++)
        {
            switch (a[i])
            {
                case "--duration": o.Duration = double.Parse(a[++i], CultureInfo.InvariantCulture); break;
                case "--warmup":   o.Warmup = double.Parse(a[++i], CultureInfo.InvariantCulture); break;
                case "--runs":     o.Runs = int.Parse(a[++i]); break;
                case "--csv":      o.CsvPath = a[++i]; break;
                case "--plots":    o.PlotsDir = a[++i]; break;
                case "--no-plots": o.NoPlots = true; break;
                case "--exe":
                    var kv = a[++i].Split('=', 2);
                    if (kv.Length == 2) o.Exes.Add(new Target(kv[0], Path.GetFullPath(kv[1])));
                    break;
                default: Console.WriteLine($"Unknown arg {a[i]}"); break;
            }
        }
        return o;
    }
}

static class Runner
{
    public static RunResult? Run(Target t, int run, Options o)
    {
        var psi = new ProcessStartInfo(t.Path)
        {
            WorkingDirectory = Path.GetDirectoryName(t.Path)!,
            UseShellExecute = false,
        };
        var sw = Stopwatch.StartNew();
        using var p = Process.Start(psi);
        if (p == null) return null;

        // Startup time: until the process owns a visible main window.
        double startupMs = -1;
        while (sw.Elapsed.TotalSeconds < 15 && !p.HasExited)
        {
            p.Refresh();
            if (p.MainWindowHandle != IntPtr.Zero) { startupMs = sw.Elapsed.TotalMilliseconds; break; }
            Thread.Sleep(5);
        }
        if (p.HasExited) return null;

        if (o.Warmup > 0) Thread.Sleep(TimeSpan.FromSeconds(o.Warmup));

        // Baseline counters so warmup/startup are excluded from CPU & IO deltas.
        var cpu0 = Cpu(p); var io0 = Io(p); var t0 = Stopwatch.GetTimestamp();
        long peakWs = 0, peakPriv = 0, peakVirt = 0; double wsSum = 0; int n = 0;

        // Sample memory every 100ms for the measurement window.
        var end = Stopwatch.StartNew();
        while (end.Elapsed.TotalSeconds < o.Duration && !p.HasExited)
        {
            try
            {
                p.Refresh();
                wsSum += p.WorkingSet64; n++;
                peakWs = Math.Max(peakWs, Math.Max(p.WorkingSet64, p.PeakWorkingSet64));
                peakPriv = Math.Max(peakPriv, p.PrivateMemorySize64);
                peakVirt = Math.Max(peakVirt, Math.Max(p.VirtualMemorySize64, p.PeakVirtualMemorySize64));
            }
            catch { break; }
            Thread.Sleep(100);
        }

        // Final readings (taken while still alive).
        double wall = Stopwatch.GetElapsedTime(t0).TotalSeconds;
        var cpu1 = Cpu(p); var io1 = Io(p);
        try { p.Refresh(); peakWs = Math.Max(peakWs, p.PeakWorkingSetSize()); } catch { }

        // Close gracefully, then force.
        try { p.CloseMainWindow(); } catch { }
        if (!p.WaitForExit(3000)) { try { p.Kill(true); } catch { } p.WaitForExit(); }

        double cpuSec = (cpu1.User + cpu1.Kernel - cpu0.User - cpu0.Kernel);
        double user = cpu1.User - cpu0.User, kern = cpu1.Kernel - cpu0.Kernel;
        const double MB = 1024.0 * 1024.0;
        return new RunResult(
            t.Name, run, startupMs, wall, cpuSec, user, kern,
            cpuSec / (wall * Environment.ProcessorCount) * 100,
            cpuSec / wall * 100,
            n > 0 ? wsSum / n / MB : 0, peakWs / MB, peakPriv / MB, peakVirt / MB,
            (io1.ReadBytes - io0.ReadBytes) / MB, (io1.WriteBytes - io0.WriteBytes) / MB,
            (long)(io1.ReadOps - io0.ReadOps), (long)(io1.WriteOps - io0.WriteOps));
    }

    static (double User, double Kernel) Cpu(Process p)
    {
        try { return (p.UserProcessorTime.TotalSeconds, p.PrivilegedProcessorTime.TotalSeconds); }
        catch { return (0, 0); }
    }

    static (ulong ReadBytes, ulong WriteBytes, ulong ReadOps, ulong WriteOps) Io(Process p)
    {
        try
        {
            if (Native.GetProcessIoCounters(p.Handle, out var c))
                return (c.ReadTransferCount, c.WriteTransferCount, c.ReadOperationCount, c.WriteOperationCount);
        }
        catch { }
        return (0, 0, 0, 0);
    }

    // PeakWorkingSet64 can lag; ask the OS directly.
    static long PeakWorkingSetSize(this Process p)
    {
        var m = new Native.PROCESS_MEMORY_COUNTERS { cb = (uint)Marshal.SizeOf<Native.PROCESS_MEMORY_COUNTERS>() };
        return Native.GetProcessMemoryInfo(p.Handle, out m, m.cb) ? (long)m.PeakWorkingSetSize : 0;
    }
}

static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    public struct IO_COUNTERS
    {
        public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount;
        public ulong ReadTransferCount, WriteTransferCount, OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PROCESS_MEMORY_COUNTERS
    {
        public uint cb, PageFaultCount;
        public nuint PeakWorkingSetSize, WorkingSetSize, QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage,
                     QuotaPeakNonPagedPoolUsage, QuotaNonPagedPoolUsage, PagefileUsage, PeakPagefileUsage;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GetProcessIoCounters(IntPtr hProcess, out IO_COUNTERS counters);

    [DllImport("psapi.dll", SetLastError = true)]
    public static extern bool GetProcessMemoryInfo(IntPtr hProcess, out PROCESS_MEMORY_COUNTERS counters, uint size);
}

static class Report
{
    static double Avg(IEnumerable<double> v) => v.Any() ? v.Average() : 0;

    public static void Print(List<RunResult> rs)
    {
        if (rs.Count == 0) { Console.WriteLine("No results."); return; }
        var sb = new StringBuilder();
        string hdr = $"{"Game",-8}{"Startup ms",11}{"Wall s",8}{"CPU s",8}{"User s",8}{"Kern s",8}{"CPU %all",10}{"CPU %core",10}{"Avg RAM MB",11}{"Peak RAM MB",12}{"Peak Priv MB",13}{"Rd MB",8}{"Wr MB",8}{"Rd ops",8}{"Wr ops",8}";
        sb.AppendLine("\n=== Averages per game ===");
        sb.AppendLine(hdr);
        sb.AppendLine(new string('-', hdr.Length));
        foreach (var g in rs.GroupBy(r => r.Name))
        {
            sb.AppendLine($"{g.Key,-8}{Avg(g.Select(r => r.StartupMs)),11:F0}{Avg(g.Select(r => r.WallSec)),8:F2}{Avg(g.Select(r => r.CpuTimeSec)),8:F2}" +
                $"{Avg(g.Select(r => r.UserSec)),8:F2}{Avg(g.Select(r => r.KernelSec)),8:F2}{Avg(g.Select(r => r.CpuUtilPct)),10:F2}{Avg(g.Select(r => r.CpuUtilCorePct)),10:F1}" +
                $"{Avg(g.Select(r => r.AvgWorkingSetMB)),11:F1}{g.Max(r => r.PeakWorkingSetMB),12:F1}{g.Max(r => r.PeakPrivateMB),13:F1}" +
                $"{Avg(g.Select(r => r.DiskReadMB)),8:F2}{Avg(g.Select(r => r.DiskWriteMB)),8:F2}{Avg(g.Select(r => (double)r.DiskReadOps)),8:F0}{Avg(g.Select(r => (double)r.DiskWriteOps)),8:F0}");
        }
        sb.AppendLine("\nCPU %all = share of total CPU capacity; CPU %core = 100 means one full core. Peak RAM = max over runs.");
        sb.AppendLine("Disk I/O = bytes transferred by the process during the measurement window (includes cached reads).");
        Console.Write(sb);
    }

    public static void WriteCsv(List<RunResult> rs, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Name,Run,StartupMs,WallSec,CpuTimeSec,UserSec,KernelSec,CpuUtilPct,CpuUtilCorePct,AvgWorkingSetMB,PeakWorkingSetMB,PeakPrivateMB,PeakVirtualMB,DiskReadMB,DiskWriteMB,DiskReadOps,DiskWriteOps");
        var c = CultureInfo.InvariantCulture;
        foreach (var r in rs)
            sb.AppendLine(string.Join(",", new object[] { r.Name, r.Run, r.StartupMs.ToString("F1", c), r.WallSec.ToString("F3", c), r.CpuTimeSec.ToString("F3", c),
                r.UserSec.ToString("F3", c), r.KernelSec.ToString("F3", c), r.CpuUtilPct.ToString("F2", c), r.CpuUtilCorePct.ToString("F2", c),
                r.AvgWorkingSetMB.ToString("F2", c), r.PeakWorkingSetMB.ToString("F2", c), r.PeakPrivateMB.ToString("F2", c), r.PeakVirtualMB.ToString("F2", c),
                r.DiskReadMB.ToString("F3", c), r.DiskWriteMB.ToString("F3", c), r.DiskReadOps, r.DiskWriteOps }));
        File.WriteAllText(path, sb.ToString());
    }
}

// Dependency-free SVG plots: one 2x2 dashboard (benchmarks.svg) of per-game averages.
static class Plots
{
    record Series(string Label, string Color, Func<RunResult, double> Sel);

    static readonly string[] GameColors = { "#2a6fdb", "#e0792b", "#2f9e6b", "#8a5cc2", "#c2415d", "#6b7280" };
    const double PW = 460, PH = 320, ML = 56, MR = 16, MT = 44, MB = 56;

    public static void Write(List<RunResult> rs, string dir)
    {
        Directory.CreateDirectory(dir);
        var games = rs.Select(r => r.Name).Distinct().ToList();
        var panels = new (string Title, string Unit, Series[] S, bool Stacked)[]
        {
            ("Startup time", "ms", new[] { new Series("startup", "", r => r.StartupMs) }, false),
            ("CPU time (user + kernel)", "s", new[] { new Series("user", "#2a6fdb", r => r.UserSec), new Series("kernel", "#e0792b", r => r.KernelSec) }, true),
            ("Memory (working set)", "MB", new[] { new Series("average", "#2f9e6b", r => r.AvgWorkingSetMB), new Series("peak", "#8a5cc2", r => r.PeakWorkingSetMB) }, false),
            ("CPU utilisation (100% = one core)", "%", new[] { new Series("cpu", "", r => r.CpuUtilCorePct) }, false),
        };

        var c = CultureInfo.InvariantCulture;
        double W = PW * 2, H = PH * 2;
        var sb = new StringBuilder();
        sb.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{W}\" height=\"{H}\" viewBox=\"0 0 {W} {H}\" font-family=\"Segoe UI, Arial, sans-serif\">");
        sb.AppendLine($"<rect width=\"{W}\" height=\"{H}\" fill=\"#ffffff\"/>");
        for (int i = 0; i < panels.Length; i++)
        {
            var p = panels[i];
            Panel(sb, (i % 2) * PW, (i / 2) * PH, p.Title, p.Unit, games, rs, p.S, p.Stacked);
        }
        sb.AppendLine("</svg>");
        var path = Path.Combine(dir, "benchmarks.svg");
        File.WriteAllText(path, sb.ToString());
        Console.WriteLine($"Plots written: {path}");
    }

    static void Panel(StringBuilder sb, double ox, double oy, string title, string unit, List<string> games,
                      List<RunResult> rs, Series[] series, bool stacked)
    {
        var c = CultureInfo.InvariantCulture;
        string F(double v) => v.ToString("0.###", c);
        double pw = PW - ML - MR, ph = PH - MT - MB;

        // mean per (game, series)
        var vals = games.Select(g => series.Select(s => rs.Where(r => r.Name == g).Select(s.Sel).DefaultIfEmpty(0).Average()).ToArray()).ToArray();
        double max = vals.Max(v => stacked ? v.Sum() : v.Max());
        double step = NiceStep(max / 4);
        double top = Math.Max(step, Math.Ceiling(max / step) * step);
        Func<double, double> Y = v => oy + MT + ph - v / top * ph;

        sb.AppendLine($"<text x=\"{F(ox + ML)}\" y=\"{F(oy + 26)}\" font-size=\"15\" font-weight=\"600\" fill=\"#1f2937\">{Esc(title)} [{Esc(unit)}]</text>");
        for (double t = 0; t <= top + step * 0.01; t += step)
        {
            double y = Y(t);
            sb.AppendLine($"<line x1=\"{F(ox + ML)}\" x2=\"{F(ox + ML + pw)}\" y1=\"{F(y)}\" y2=\"{F(y)}\" stroke=\"#e5e7eb\"/>");
            sb.AppendLine($"<text x=\"{F(ox + ML - 6)}\" y=\"{F(y + 4)}\" font-size=\"11\" text-anchor=\"end\" fill=\"#6b7280\">{F(t)}</text>");
        }

        double groupW = pw / games.Count, inner = groupW * 0.7;
        int bars = stacked ? 1 : series.Length;
        double barW = inner / bars;
        for (int g = 0; g < games.Count; g++)
        {
            double gx = ox + ML + g * groupW + (groupW - inner) / 2;
            double acc = 0;
            for (int s = 0; s < series.Length; s++)
            {
                double v = vals[g][s];
                string color = series[s].Color != "" ? series[s].Color : GameColors[g % GameColors.Length];
                double x = stacked ? gx : gx + s * barW;
                double y0 = Y(stacked ? acc : 0), y1 = Y(stacked ? acc + v : v);
                sb.AppendLine($"<rect x=\"{F(x)}\" y=\"{F(y1)}\" width=\"{F(barW - 2)}\" height=\"{F(Math.Max(0, y0 - y1))}\" fill=\"{color}\"/>");
                if (!stacked)
                    sb.AppendLine($"<text x=\"{F(x + (barW - 2) / 2)}\" y=\"{F(y1 - 4)}\" font-size=\"10\" text-anchor=\"middle\" fill=\"#374151\">{Fmt(v)}</text>");
                if (stacked) acc += v;
            }
            if (stacked)
                sb.AppendLine($"<text x=\"{F(gx + barW / 2 - 1)}\" y=\"{F(Y(acc) - 4)}\" font-size=\"10\" text-anchor=\"middle\" fill=\"#374151\">{Fmt(acc)}</text>");
            sb.AppendLine($"<text x=\"{F(ox + ML + g * groupW + groupW / 2)}\" y=\"{F(oy + MT + ph + 18)}\" font-size=\"12\" text-anchor=\"middle\" fill=\"#1f2937\">{Esc(games[g])}</text>");
        }
        sb.AppendLine($"<line x1=\"{F(ox + ML)}\" x2=\"{F(ox + ML + pw)}\" y1=\"{F(Y(0))}\" y2=\"{F(Y(0))}\" stroke=\"#9ca3af\"/>");

        if (series.Length > 1)
        {
            double lx = ox + ML;
            foreach (var s in series)
            {
                sb.AppendLine($"<rect x=\"{F(lx)}\" y=\"{F(oy + PH - 24)}\" width=\"10\" height=\"10\" fill=\"{s.Color}\"/>");
                sb.AppendLine($"<text x=\"{F(lx + 14)}\" y=\"{F(oy + PH - 15)}\" font-size=\"11\" fill=\"#374151\">{Esc(s.Label)}</text>");
                lx += 70;
            }
        }
    }

    static double NiceStep(double raw)
    {
        if (raw <= 0) return 1;
        double mag = Math.Pow(10, Math.Floor(Math.Log10(raw))), n = raw / mag;
        return (n <= 1 ? 1 : n <= 2 ? 2 : n <= 5 ? 5 : 10) * mag;
    }

    static string Fmt(double v) => v >= 100 ? v.ToString("F0", CultureInfo.InvariantCulture) : v.ToString("F1", CultureInfo.InvariantCulture);
    static string Esc(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
