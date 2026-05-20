using System.Text.Json.Serialization;

namespace C9Timer.Models;

public class AppSettings
{
    [JsonPropertyName("appearance")]
    public AppearanceSettings Appearance { get; set; } = new();

    [JsonPropertyName("notification")]
    public NotificationSettings Notification { get; set; } = new();

    [JsonPropertyName("overlay")]
    public OverlaySettings Overlay { get; set; } = new();

    [JsonPropertyName("hotkeys")]
    public HotkeySettings Hotkeys { get; set; } = new();

    [JsonPropertyName("general")]
    public GeneralSettings General { get; set; } = new();

    [JsonPropertyName("bossListView")]
    public BossListViewSettings BossListView { get; set; } = new();

    [JsonPropertyName("logWatcher")]
    public LogWatcherSettings LogWatcher { get; set; } = new();

    [JsonPropertyName("server")]
    public ServerSettings Server { get; set; } = new();
}

public class AppearanceSettings
{
    [JsonPropertyName("theme")]
    public string Theme { get; set; } = "system";

    [JsonPropertyName("language")]
    public string Language { get; set; } = "zh-CN";
}

public class NotificationSettings
{
    [JsonPropertyName("warningTime")]
    public int WarningTime { get; set; } = 5;

    [JsonPropertyName("soundEnabled")]
    public bool SoundEnabled { get; set; } = true;

    [JsonPropertyName("volume")]
    public int Volume { get; set; } = 70;
}

public class OverlaySettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    [JsonPropertyName("opacity")]
    public int Opacity { get; set; } = 80;

    [JsonPropertyName("alwaysOnTop")]
    public bool AlwaysOnTop { get; set; } = true;
}

public class HotkeySettings
{
    [JsonPropertyName("showHideMain")]
    public string ShowHideMain { get; set; } = "Ctrl+Shift+B";

    [JsonPropertyName("showHideOverlay")]
    public string ShowHideOverlay { get; set; } = string.Empty;

    [JsonPropertyName("prevMap")]
    public string PrevMap { get; set; } = "Ctrl+Up";

    [JsonPropertyName("nextMap")]
    public string NextMap { get; set; } = "Ctrl+Down";

    [JsonPropertyName("mapHotkeys")]
    public Dictionary<string, string> MapHotkeys { get; set; } = new();

    [JsonPropertyName("prevBoss")]
    public string PrevBoss { get; set; } = "Up";

    [JsonPropertyName("nextBoss")]
    public string NextBoss { get; set; } = "Down";

    [JsonPropertyName("killSelectedBoss")]
    public string KillSelectedBoss { get; set; } = "Enter";
}

public class GeneralSettings
{
    [JsonPropertyName("startWithSystem")]
    public bool StartWithSystem { get; set; }

    [JsonPropertyName("minimizeToTray")]
    public bool MinimizeToTray { get; set; } = true;

    [JsonPropertyName("autoBackup")]
    public bool AutoBackup { get; set; } = true;
}

public class BossListViewSettings
{
    [JsonPropertyName("groupMode")]
    public string GroupMode { get; set; } = "map";

    [JsonPropertyName("sortMode")]
    public string SortMode { get; set; } = "smart";
}

public class LogWatcherSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    [JsonPropertyName("logDirectory")]
    public string LogDirectory { get; set; } = string.Empty;

    [JsonPropertyName("processName")]
    public string ProcessName { get; set; } = "javaw.exe";
}

public class ServerSettings
{
    [JsonPropertyName("autoReconnect")]
    public bool AutoReconnect { get; set; } = true;
}
