using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PhoneBox.Agent;

/// <summary>
/// The phone's controls for one running Claude Code session: bring its terminal to the front, interrupt it (Esc),
/// switch its permission mode (Shift+Tab) and stop it. Claude Code has no API for these, so the keys are pressed in
/// the session's own terminal window, and only after that window is confirmed to be in front: a key must never land
/// in whatever other app happens to have the focus. Stop ends the session's process (SIGTERM, or Kill on Windows),
/// and only the process the session monitor sees for that session. All of it stays off until Settings › Claude Code ›
/// "Control running sessions from the phone" is on (<see cref="ClaudeConfig.SessionActions"/>).
/// </summary>
public static class ClaudeSessionControl
{
    public const string Focus = "focus", Interrupt = "interrupt", Mode = "mode", Stop = "stop";

    /// <summary>The ops the phone may ask for.</summary>
    public static bool Known(string? op) => op is Focus or Interrupt or Mode or Stop;

    /// <summary>Replaces the platform work in tests: (op, pid) → error or null.</summary>
    internal static Func<string, int, string?>? TestSink;

    /// <summary>Runs one op on the session's process; null when it was done, or the reason it was not.</summary>
    public static string? Run(string op, int pid)
    {
        if (!Known(op)) return "Unknown action";
        if (pid <= 1) return "The session's process is not known on this computer";
        if (TestSink is not null) return TestSink(op, pid);
        try
        {
            if (op == Stop) return StopProcess(pid);
            if (!BringToFront(pid)) return "The session's terminal window could not be brought to the front";
            if (op == Interrupt) KeySender.SendKeys("esc");
            else if (op == Mode) KeySender.SendKeys("shift+tab");
            return null;
        }
        catch (Exception e) { return "The computer refused it: " + e.Message; }
    }

    /// <summary>The process ids from <paramref name="pid"/> up to the first system process, nearest first.</summary>
    internal static List<int> Ancestors(int pid, Func<int, int?> parentOf)
    {
        var chain = new List<int>();
        for (var p = pid; p > 1 && chain.Count < 16 && !chain.Contains(p); p = parentOf(p) ?? 0) chain.Add(p);
        return chain;
    }

    private static string? StopProcess(int pid)
    {
        using var p = Process.GetProcessById(pid);
        // the monitor saw this pid for the session a moment ago; still, a pid the system has handed to another program
        // since must not be stopped, so the name has to look like Claude Code (its own binary, or node running it)
        var name = p.ProcessName.ToLowerInvariant();
        if (!name.Contains("claude") && name is not ("node" or "node.exe" or "bun"))
            return "The session's process is no longer Claude Code";
#if WINDOWS
        p.Kill(entireProcessTree: false);
#else
        if (Sh.Run("kill", "-TERM", pid.ToString()) is null) return "The session could not be stopped";
#endif
        return null;
    }

#if WINDOWS
    private static bool BringToFront(int pid)
    {
        var parents = ParentMap();
        foreach (var id in Ancestors(pid, p => parents.TryGetValue(p, out var pp) ? pp : null))
        {
            nint handle;
            try { using var proc = Process.GetProcessById(id); handle = proc.MainWindowHandle; }
            catch { continue; }
            if (handle == 0) continue;
            ShowWindow(handle, IsIconic(handle) ? 9 : 5);
            if (!SetForegroundWindow(handle)) { KeySender.NudgeInput(); SetForegroundWindow(handle); }
            for (var i = 0; i < 10 && GetForegroundWindow() != handle; i++) Thread.Sleep(50);
            return GetForegroundWindow() == handle;
        }
        return false;
    }

    private static Dictionary<int, int> ParentMap()
    {
        var map = new Dictionary<int, int>();
        var snap = CreateToolhelp32Snapshot(2 /* TH32CS_SNAPPROCESS */, 0);
        if (snap == -1) return map;
        try
        {
            var e = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32>() };
            if (!Process32First(snap, ref e)) return map;
            do map[(int)e.th32ProcessID] = (int)e.th32ParentProcessID; while (Process32Next(snap, ref e));
        }
        finally { CloseHandle(snap); }
        return map;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PROCESSENTRY32
    {
        public uint dwSize, cntUsage, th32ProcessID; public nint th32DefaultHeapID; public uint th32ModuleID, cntThreads, th32ParentProcessID;
        public int pcPriClassBase; public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
    }
    [DllImport("kernel32.dll", SetLastError = true)] private static extern nint CreateToolhelp32Snapshot(uint flags, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] private static extern bool Process32First(nint snap, ref PROCESSENTRY32 e);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] private static extern bool Process32Next(nint snap, ref PROCESSENTRY32 e);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(nint h);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint h, int cmd);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint h);
#else
    private static int? ParentOf(int pid) =>
        int.TryParse(Sh.Run("ps", "-o", "ppid=", "-p", pid.ToString())?.Trim(), out var pp) ? pp : null;

    private static bool BringToFront(int pid)
    {
        var chain = Ancestors(pid, ParentOf);
        if (OperatingSystem.IsMacOS()) return MacFront(pid, chain);
        // Linux (X11): the first ancestor that owns a window is the terminal; Wayland gives no way to raise it
        foreach (var id in chain)
        {
            var win = Sh.Run("xdotool", "search", "--pid", id.ToString())?.Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
            if (win is null) continue;
            if (Sh.Run("xdotool", "windowactivate", "--sync", win) is null) return false;
            return Sh.Run("xdotool", "getactivewindow")?.Trim() == win;
        }
        return false;
    }

    // Terminal and iTerm2 can select the very tab by its tty; any other terminal (Ghostty, VS Code, Warp…) is brought
    // to the front as an app, which is its last focused window.
    private static bool MacFront(int pid, List<int> chain)
    {
        var tty = Sh.Run("ps", "-o", "tty=", "-p", pid.ToString())?.Trim();
        if (tty is { Length: > 0 } && tty != "??")
        {
            var dev = "/dev/" + tty;
            // iTerm2's session servers are not always children of the app, so the check here is the app's name
            if (Osa(TerminalTab, dev) == "ok") return FrontName() == "Terminal";
            if (Directory.Exists("/Applications/iTerm.app") && Osa(ITermTab, dev) == "ok") return FrontName() == "iTerm2";
        }
        foreach (var id in chain.Skip(1))
        {
            if (Osa("on run argv\ntell application \"System Events\" to set frontmost of (first process whose unix id is (item 1 of argv as integer)) to true\nreturn \"ok\"\nend run", id.ToString()) != "ok")
                continue;
            Thread.Sleep(150);
            return FrontIsIn(chain);
        }
        return false;
    }

    private static bool FrontIsIn(List<int> chain)
    {
        Thread.Sleep(100);
        return int.TryParse(Osa("tell application \"System Events\" to get unix id of first process whose frontmost is true"), out var front)
            && chain.Contains(front);
    }

    private static string? FrontName()
    {
        Thread.Sleep(150);
        return Osa("tell application \"System Events\" to get name of first process whose frontmost is true");
    }

    private static string? Osa(string script, params string[] args) =>
        Sh.RunWithTimeout(4000, "osascript", ["-e", script, .. args])?.Trim();

    private const string TerminalTab = """
        on run argv
          if application "Terminal" is not running then return ""
          tell application "Terminal"
            repeat with w in windows
              repeat with t in tabs of w
                if tty of t is (item 1 of argv) then
                  set selected of t to true
                  set index of w to 1
                  activate
                  return "ok"
                end if
              end repeat
            end repeat
          end tell
          return ""
        end run
        """;

    private const string ITermTab = """
        on run argv
          if application id "com.googlecode.iterm2" is not running then return ""
          tell application id "com.googlecode.iterm2"
            repeat with w in windows
              repeat with t in tabs of w
                repeat with s in sessions of t
                  if tty of s is (item 1 of argv) then
                    select w
                    select t
                    select s
                    activate
                    return "ok"
                  end if
                end repeat
              end repeat
            end repeat
          end tell
          return ""
        end run
        """;
#endif
}
