using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace VN;

public partial class MainWindow : Window
{
    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VNGaming");
    static string F(string n) => Path.Combine(Dir, n);
    record Backup(string Plan, bool? Animations);
    ulong lastIdle, lastTotal;
    CheckBox[] Boxes => new[] { Temp, Dns, Thumbs, Bin, Power, Anim };

    public MainWindow()
    {
        InitializeComponent();
        Directory.CreateDirectory(Dir);
        try
        {
            var on = JsonSerializer.Deserialize<string[]>(File.ReadAllText(F("prefs.json"))) ?? Array.Empty<string>();
            foreach (var b in Boxes) b.IsChecked = on.Contains(b.Name, StringComparer.Ordinal);
        }
        catch
        {
            Temp.IsChecked = Dns.IsChecked = true;
        }
        Closing += (_, _) => File.WriteAllText(F("prefs.json"),
            JsonSerializer.Serialize(Boxes.Where(b => b.IsChecked == true).Select(b => b.Name)));
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => Refresh();
        timer.Start();
        Refresh();
    }

    void Refresh()
    {
        try
        {
            double cpu = 0;
            if (GetSystemTimes(out var idle, out var kernel, out var user))
            {
                ulong total = kernel + user;
                ulong dt = total >= lastTotal ? total - lastTotal : 0;
                ulong idleDelta = idle >= lastIdle ? idle - lastIdle : 0;
                cpu = lastTotal == 0 || dt == 0 ? 0 : Math.Clamp(100.0 * (dt - Math.Min(dt, idleDelta)) / dt, 0, 100);
                lastIdle = idle;
                lastTotal = total;
            }

            var m = new MemStatus { Length = (uint)Marshal.SizeOf<MemStatus>() };
            if (!GlobalMemoryStatusEx(ref m)) throw new InvalidOperationException("Windows memory information is unavailable.");
            var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
            int processCount;
            var processes = Process.GetProcesses();
            processCount = processes.Length;
            foreach (var process in processes) process.Dispose();
            double diskUsed = d.TotalSize == 0 ? 0 : 100.0 * (d.TotalSize - d.TotalFreeSpace) / d.TotalSize;
            Stats.Text = $"CPU {cpu:0}%   RAM {m.Load}% ({m.Avail / 1073741824.0:0.0} GB free)   " +
                $"Disk {diskUsed:0}%   Processes {processCount}\n{Environment.OSVersion.VersionString}";
        }
        catch (Exception ex)
        {
            Stats.Text = $"System monitoring temporarily unavailable: {ex.Message}";
        }
    }

    void Log(string s)
    {
        var line = $"{DateTime.Now:HH:mm:ss}  {s}";
        Report.Items.Add(line);
        Report.ScrollIntoView(line);
        File.AppendAllText(F("log.txt"), $"{DateTime.Today:yyyy-MM-dd} {line}{Environment.NewLine}");
    }

    static string Run(string exe, string args)
    {
        using var p = Process.Start(new ProcessStartInfo(exe, args)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        }) ?? throw new InvalidOperationException($"Could not start {exe}.");

        string output = p.StandardOutput.ReadToEnd();
        string error = p.StandardError.ReadToEnd();
        if (!p.WaitForExit(15000))
        {
            try { p.Kill(true); } catch { }
            throw new TimeoutException($"{exe} did not finish within 15 seconds.");
        }
        if (p.ExitCode != 0)
            throw new Exception($"{exe} failed (code {p.ExitCode}): {error.Trim()}");
        return output;
    }

    static string Delete(string folder, string pattern, TimeSpan minAge)
    {
        if (!Directory.Exists(folder)) return "folder not found; nothing to clean";
        int done = 0, skipped = 0;
        var opt = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        try
        {
            foreach (var f in Directory.EnumerateFiles(folder, pattern, opt))
            {
                try
                {
                    if (DateTime.Now - File.GetLastWriteTime(f) < minAge) continue;
                    File.Delete(f);
                    done++;
                }
                catch { skipped++; }
            }
        }
        catch (Exception ex) { throw new IOException($"Could not scan cleanup folder: {ex.Message}", ex); }
        return $"{done} files deleted, {skipped} skipped (in use or protected)";
    }

    static Backup Load()
    {
        if (!File.Exists(F("backup.json"))) return new Backup(null, null);
        return JsonSerializer.Deserialize<Backup>(File.ReadAllText(F("backup.json")))
            ?? throw new InvalidDataException("The saved settings backup is empty or invalid. It was preserved for recovery.");
    }

    static void Save(Backup b)
    {
        string temp = F("backup.json.tmp");
        File.WriteAllText(temp, JsonSerializer.Serialize(b));
        File.Move(temp, F("backup.json"), true);
    }

    static string HighPerformance()
    {
        const string highPerformanceGuid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
        string current = Regex.Match(Run("powercfg", "/getactivescheme"), "[0-9a-fA-F-]{36}").Value;
        if (string.IsNullOrWhiteSpace(current)) throw new InvalidOperationException("Windows did not report the active power plan.");
        string plans = Run("powercfg", "/list");
        if (!plans.Contains(highPerformanceGuid, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The High Performance plan is not available on this PC. Choose another power plan in Windows Settings.");
        var b = Load();
        if (b.Plan == null && !current.Equals(highPerformanceGuid, StringComparison.OrdinalIgnoreCase)) Save(b with { Plan = current });
        Run("powercfg", $"/setactive {highPerformanceGuid}");
        return current.Equals(highPerformanceGuid, StringComparison.OrdinalIgnoreCase) ? "already active" : "High Performance plan enabled";
    }

    static void SetAnimations(bool on)
    {
        // SPI_SETCLIENTAREAANIMATION takes the BOOL in uiParam, not pvParam.
        if (!SystemParametersInfo(0x1043, on ? 1u : 0u, IntPtr.Zero, 3))
            throw new Exception("Windows refused the animation setting change");
    }

    static string AnimationsOff()
    {
        int now = 0;
        if (!SystemParametersInfoGet(0x1042, 0, ref now, 0)) throw new Exception("could not read setting");
        var b = Load();
        if (b.Animations == null) Save(b with { Animations = now != 0 });
        SetAnimations(false);
        return "animations off";
    }

    async void Boost(object sender, RoutedEventArgs e)
    {
        bool emptyBin = Bin.IsChecked == true && MessageBox.Show("Permanently delete everything in the Recycle Bin?", "Confirm", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
        var tasks = new (CheckBox box, Func<string> work)[]
        {
            (Temp, () => Delete(Path.GetTempPath(), "*", TimeSpan.FromDays(1))),
            (Dns, () => { Run("ipconfig", "/flushdns"); return "done"; }),
            (Thumbs, () => Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Explorer"), "thumbcache_*.db", TimeSpan.Zero)),
            (Bin, () => SHEmptyRecycleBin(IntPtr.Zero, null, 7) == 0 ? "emptied" : "nothing emptied"),
            (Power, HighPerformance),
            (Anim, AnimationsOff),
        };
        BoostButton.IsEnabled = false;
        Bar.Maximum = tasks.Length; Bar.Value = 0;
        foreach (var (box, work) in tasks)
        {
            if (box.IsChecked != true || (box == Bin && !emptyBin)) Log($"SKIPPED  {box.Content}");
            else
            {
                try { var result = await Task.Run(work); Log($"OK  {box.Content}: {result}"); }
                catch (Exception ex) { Log($"FAILED  {box.Content}: {ex.Message}"); }
            }
            Bar.Value++;
        }
        BoostButton.IsEnabled = true;
    }

    void Gaming(object s, RoutedEventArgs e) => Select(Temp, Dns, Power);
    void Performance(object s, RoutedEventArgs e) => Select(Power, Anim);
    void Select(params CheckBox[] on)
    {
        foreach (var b in Boxes) b.IsChecked = on.Contains(b);
        Log("Mode selected. Press BOOST to apply.");
    }

    void Restore(object s, RoutedEventArgs e)
    {
        try
        {
            var b = Load();
            if (b.Plan != null) Run("powercfg", $"/setactive {b.Plan}");
            if (b.Animations != null) SetAnimations(b.Animations.Value);
            File.Delete(F("backup.json"));
            Power.IsChecked = Anim.IsChecked = false;
            Log("Previous power plan and animation settings restored.");
        }
        catch (Exception ex) { Log($"Restore failed: {ex.Message}"); }
    }

    void Open(object s, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo((string)((Button)s).Tag) { UseShellExecute = true }); }
        catch (Exception ex) { Log($"Could not open: {ex.Message}"); }
    }

    async void Ping(object s, RoutedEventArgs e)
    {
        try
        {
            using var p = new Ping();
            var r = await p.SendPingAsync("1.1.1.1", 3000);
            Log(r.Status == IPStatus.Success ? $"Ping {r.RoundtripTime} ms" : $"Ping: {r.Status}");
        }
        catch (Exception ex) { Log($"Ping failed: {ex.Message}"); }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MemStatus { public uint Length, Load; public ulong Total, Avail, TotalPage, AvailPage, TotalVirtual, AvailVirtual, Extended; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemStatus m);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool SystemParametersInfo(uint action, uint p, IntPtr value, uint flags);
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool SystemParametersInfoGet(uint action, uint p, ref int value, uint flags);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr hwnd, string root, uint flags);
}
