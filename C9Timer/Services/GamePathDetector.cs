using System.Diagnostics;
using Microsoft.Win32;

namespace C9Timer.Services;

public static class GamePathDetector
{
    private static readonly string[] KnownLogSubPaths = ["log", "logs", "Log", "Logs", "chatlog", "ChatLog"];

    private static readonly string[] RegistryPaths =
    [
        @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
        @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
        @"SOFTWARE\WOW6432Node\Webzen\C9",
        @"SOFTWARE\Webzen\C9",
    ];

    private static readonly string[] GameFolderNames =
    [
        "C9", "第九大陆", "Continent of the Ninth Seal", "C9_CN", "c9"
    ];

    private static readonly string[] CommonRoots =
    [
        @"C:\Games",
        @"D:\Games",
        @"E:\Games",
        @"C:\Program Files",
        @"C:\Program Files (x86)",
        @"D:\Program Files",
        @"D:\Program Files (x86)",
        @"C:\Webzen",
        @"D:\Webzen",
    ];

    public static List<string> DetectLogDirectories()
    {
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Strategy 1: Find from running process
        var fromProcess = DetectFromRunningProcess();
        if (fromProcess != null) candidates.Add(fromProcess);

        // Strategy 2: Registry scan
        foreach (var path in DetectFromRegistry())
            candidates.Add(path);

        // Strategy 3: Common directory scan
        foreach (var path in DetectFromCommonPaths())
            candidates.Add(path);

        return candidates.Where(Directory.Exists).ToList();
    }

    private static string? DetectFromRunningProcess()
    {
        try
        {
            var processes = Process.GetProcessesByName("javaw");
            foreach (var proc in processes)
            {
                try
                {
                    var mainModule = proc.MainModule;
                    if (mainModule?.FileName == null) continue;

                    var dir = Path.GetDirectoryName(mainModule.FileName);
                    if (dir == null) continue;

                    var logDir = FindLogDirIn(dir);
                    if (logDir != null) return logDir;

                    var parent = Path.GetDirectoryName(dir);
                    if (parent != null)
                    {
                        logDir = FindLogDirIn(parent);
                        if (logDir != null) return logDir;
                    }
                }
                catch { }
            }
        }
        catch { }
        return null;
    }

    private static List<string> DetectFromRegistry()
    {
        var results = new List<string>();
        try
        {
            foreach (var regPath in RegistryPaths)
            {
                using var key = Registry.LocalMachine.OpenSubKey(regPath);
                if (key == null) continue;

                if (regPath.Contains("Uninstall"))
                {
                    foreach (var subKeyName in key.GetSubKeyNames())
                    {
                        using var subKey = key.OpenSubKey(subKeyName);
                        if (subKey == null) continue;

                        var displayName = subKey.GetValue("DisplayName")?.ToString() ?? "";
                        if (!IsC9Game(displayName)) continue;

                        var installLocation = subKey.GetValue("InstallLocation")?.ToString();
                        if (string.IsNullOrEmpty(installLocation)) continue;

                        var logDir = FindLogDirIn(installLocation);
                        if (logDir != null) results.Add(logDir);
                    }
                }
                else
                {
                    var installPath = key.GetValue("InstallPath")?.ToString()
                                  ?? key.GetValue("Path")?.ToString();
                    if (!string.IsNullOrEmpty(installPath))
                    {
                        var logDir = FindLogDirIn(installPath);
                        if (logDir != null) results.Add(logDir);
                    }
                }
            }
        }
        catch { }
        return results;
    }

    private static List<string> DetectFromCommonPaths()
    {
        var results = new List<string>();
        foreach (var root in CommonRoots)
        {
            if (!Directory.Exists(root)) continue;

            foreach (var folderName in GameFolderNames)
            {
                var gamePath = Path.Combine(root, folderName);
                if (!Directory.Exists(gamePath)) continue;

                var logDir = FindLogDirIn(gamePath);
                if (logDir != null)
                {
                    results.Add(logDir);
                }
                else
                {
                    results.Add(gamePath);
                }
            }
        }

        // Also check Steam library folders
        var steamPaths = GetSteamLibraryPaths();
        foreach (var steamPath in steamPaths)
        {
            var commonPath = Path.Combine(steamPath, "steamapps", "common");
            if (!Directory.Exists(commonPath)) continue;

            foreach (var folderName in GameFolderNames)
            {
                var gamePath = Path.Combine(commonPath, folderName);
                if (!Directory.Exists(gamePath)) continue;

                var logDir = FindLogDirIn(gamePath);
                if (logDir != null) results.Add(logDir);
                else results.Add(gamePath);
            }
        }

        return results;
    }

    private static string? FindLogDirIn(string baseDir)
    {
        foreach (var sub in KnownLogSubPaths)
        {
            var candidate = Path.Combine(baseDir, sub);
            if (Directory.Exists(candidate))
            {
                var hasLogs = Directory.GetFiles(candidate, "*.log").Length > 0
                           || Directory.GetFiles(candidate, "*.txt").Length > 0;
                if (hasLogs) return candidate;
            }
        }

        // Check if baseDir itself contains log files
        try
        {
            var logFiles = Directory.GetFiles(baseDir, "*.log");
            if (logFiles.Length > 0) return baseDir;
        }
        catch { }

        return null;
    }

    private static bool IsC9Game(string name)
    {
        var lower = name.ToLowerInvariant();
        return lower.Contains("c9") || lower.Contains("第九大陆")
            || lower.Contains("continent of the ninth");
    }

    private static List<string> GetSteamLibraryPaths()
    {
        var paths = new List<string>();
        try
        {
            var defaultSteam = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                "Steam");
            if (Directory.Exists(defaultSteam))
                paths.Add(defaultSteam);

            using var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Valve\Steam");
            var steamPath = key?.GetValue("SteamPath")?.ToString();
            if (!string.IsNullOrEmpty(steamPath) && Directory.Exists(steamPath))
                paths.Add(steamPath);

            // Parse libraryfolders.vdf for additional library paths
            var vdfPath = Path.Combine(defaultSteam, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdfPath))
            {
                var content = File.ReadAllText(vdfPath);
                var matches = System.Text.RegularExpressions.Regex.Matches(
                    content, @"""path""\s+""([^""]+)""");
                foreach (System.Text.RegularExpressions.Match m in matches)
                {
                    var p = m.Groups[1].Value.Replace(@"\\", @"\");
                    if (Directory.Exists(p)) paths.Add(p);
                }
            }
        }
        catch { }
        return paths.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}
