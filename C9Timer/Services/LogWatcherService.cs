using System.Diagnostics;
using System.Text.RegularExpressions;

namespace C9Timer.Services;

/// <summary>
/// 日志监听服务 - 实时监听游戏日志文件，自动检测 Boss 击杀事件
/// </summary>
public class LogWatcherService : ILogWatcherService
{
    private static readonly Regex MonsterPattern = new(
        @"\[(\d{2}):(\d{2}):(\d{2})\].*?(十万|百万|千万|亿万)年混兽\?([\u4e00-\u9fa5]{2,10})\s*身上摸到了\s*(\d+(\.\d+)?)\s*金币",
        RegexOptions.Compiled);

    private CancellationTokenSource? _cts;
    private Task? _watchTask;
    private readonly HashSet<string> _seenLines = new();
    private string _logDirectory = string.Empty;
    private string _processName = "javaw.exe";
    private bool _disposed;

    public event EventHandler<LogKillDetectedEventArgs>? KillDetected;
    public event EventHandler<string>? StatusChanged;

    public bool IsWatching { get; private set; }
    public string CurrentStatus { get; private set; } = "未启动";

    public void Start(string logDirectory, string processName)
    {
        if (IsWatching) Stop();

        _logDirectory = logDirectory;
        _processName = processName;
        _seenLines.Clear();
        _cts = new CancellationTokenSource();
        IsWatching = true;

        _watchTask = Task.Run(() => WatchLoopAsync(_cts.Token));
    }

    public void Stop()
    {
        if (!IsWatching) return;

        _cts?.Cancel();
        IsWatching = false;
        SetStatus("已停止");
    }

    private async Task WatchLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                // 检查游戏进程
                if (!IsGameRunning())
                {
                    SetStatus("等待游戏启动...");
                    await Task.Delay(3000, ct);
                    continue;
                }

                // 查找最新日志文件
                var logFile = GetLatestLogFile();
                if (logFile == null)
                {
                    SetStatus("未找到日志文件");
                    await Task.Delay(3000, ct);
                    continue;
                }

                SetStatus($"监听中: {Path.GetFileName(logFile)}");
                await TailLogAsync(logFile, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"日志监听异常: {ex.Message}");
                SetStatus($"异常: {ex.Message}");
                await Task.Delay(5000, ct);
            }
        }
    }

    private async Task TailLogAsync(string filePath, CancellationToken ct)
    {
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        fs.Seek(0, SeekOrigin.End);
        using var reader = new StreamReader(fs, System.Text.Encoding.GetEncoding("GBK"));

        while (!ct.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(ct);
            if (line == null)
            {
                // 检查文件是否被替换（新日志文件）
                var latestLog = GetLatestLogFile();
                if (latestLog != null && latestLog != filePath)
                {
                    return; // 退出当前文件监听，外层循环会切换到新文件
                }

                await Task.Delay(300, ct);
                continue;
            }

            line = line.Trim();
            if (string.IsNullOrEmpty(line)) continue;

            ParseLine(line);
        }
    }

    private void ParseLine(string line)
    {
        if (_seenLines.Contains(line)) return;
        _seenLines.Add(line);

        // 限制缓存大小，防止内存泄漏 - 保留最近的一半，避免全部清除导致重复处理
        if (_seenLines.Count > 10000)
        {
            var toKeep = _seenLines.Skip(_seenLines.Count / 2).ToHashSet();
            _seenLines.Clear();
            foreach (var item in toKeep)
                _seenLines.Add(item);
        }

        var match = MonsterPattern.Match(line);
        if (!match.Success) return;

        var h = int.Parse(match.Groups[1].Value);
        var m = int.Parse(match.Groups[2].Value);
        var s = int.Parse(match.Groups[3].Value);
        var yearLevel = match.Groups[4].Value;
        var monsterName = match.Groups[5].Value;
        var gold = double.Parse(match.Groups[6].Value);

        var args = new LogKillDetectedEventArgs
        {
            LogTime = new TimeSpan(h, m, s),
            YearLevel = yearLevel,
            MonsterName = monsterName,
            Gold = gold
        };

        System.Diagnostics.Debug.WriteLine($"[日志监听] 检测到击杀: {yearLevel}年 {monsterName}, 金币: {gold}");
        KillDetected?.Invoke(this, args);
    }

    private bool IsGameRunning()
    {
        try
        {
            return Process.GetProcessesByName(
                Path.GetFileNameWithoutExtension(_processName)).Length > 0;
        }
        catch
        {
            return false;
        }
    }

    private string? GetLatestLogFile()
    {
        if (!Directory.Exists(_logDirectory)) return null;

        return Directory.GetFiles(_logDirectory)
            .Where(f => f.EndsWith(".log", StringComparison.OrdinalIgnoreCase)
                     || f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(File.GetLastWriteTime)
            .FirstOrDefault();
    }

    private void SetStatus(string status)
    {
        CurrentStatus = status;
        StatusChanged?.Invoke(this, status);
    }

    public void Dispose()
    {
        if (_disposed) return;
        Stop();
        _cts?.Dispose();
        _disposed = true;
    }
}
