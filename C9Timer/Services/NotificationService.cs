using CommunityToolkit.WinUI.Notifications;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace C9Timer.Services;

/// <summary>
/// Windows 通知服务实现 - 支持短时间内多条通知合并发送
/// </summary>
public class NotificationService : INotificationService
{
    private const string AppId = "C9Timer";

    // Win32 API 播放系统声音
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool MessageBeep(uint uType);

    private const uint MB_ICONASTERISK = 0x00000040;
    private const uint MB_ICONEXCLAMATION = 0x00000030;

    // 通知合并缓冲（3 秒内的通知合并为一条）
    private static readonly TimeSpan BatchDelay = TimeSpan.FromSeconds(3);
    private readonly List<(string title, string body, bool isWarning)> _pendingNotifications = new();
    private CancellationTokenSource? _batchCts;
    private readonly object _batchLock = new();

    public NotificationService()
    {
        try
        {
            ToastNotificationManagerCompat.OnActivated += OnNotificationActivated;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"初始化通知系统失败: {ex.Message}");
        }
    }

    private void PlayAlertSound(bool isWarning = false)
    {
        try
        {
            var settings = App.SettingsViewModel?.Settings?.Notification;
            if (settings == null || !settings.SoundEnabled) return;
            MessageBeep(isWarning ? MB_ICONEXCLAMATION : MB_ICONASTERISK);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"播放提示音失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 将通知加入缓冲队列，延迟合并发送
    /// </summary>
    private void EnqueueNotification(string title, string body, bool isWarning)
    {
        lock (_batchLock)
        {
            _pendingNotifications.Add((title, body, isWarning));

            // 取消之前的延迟发送，重新计时
            _batchCts?.Cancel();
            _batchCts = new CancellationTokenSource();
            var token = _batchCts.Token;

            _ = Task.Delay(BatchDelay, token).ContinueWith(_ =>
            {
                FlushNotifications();
            }, TaskContinuationOptions.OnlyOnRanToCompletion);
        }
    }

    /// <summary>
    /// 将缓冲区中的通知合并发送
    /// </summary>
    private void FlushNotifications()
    {
        List<(string title, string body, bool isWarning)> batch;
        lock (_batchLock)
        {
            if (_pendingNotifications.Count == 0) return;
            batch = new List<(string, string, bool)>(_pendingNotifications);
            _pendingNotifications.Clear();
        }

        try
        {
            var hasWarning = batch.Any(n => n.isWarning);
            PlayAlertSound(isWarning: hasWarning);

            if (batch.Count == 1)
            {
                // 单条通知，直接发送
                var n = batch[0];
                new ToastContentBuilder()
                    .AddText(n.title)
                    .AddText(n.body)
                    .AddButton(new ToastButton()
                        .SetContent("查看")
                        .AddArgument("action", "view"))
                    .Show();
            }
            else
            {
                // 多条通知，合并为一条
                var warnings = batch.Where(n => n.isWarning).ToList();
                var spawns = batch.Where(n => !n.isWarning).ToList();

                var builder = new ToastContentBuilder();

                if (spawns.Count > 0 && warnings.Count > 0)
                {
                    builder.AddText($"{spawns.Count} 个 Boss 已刷新，{warnings.Count} 个即将刷新");
                }
                else if (spawns.Count > 0)
                {
                    builder.AddText($"{spawns.Count} 个 Boss 已刷新");
                }
                else
                {
                    builder.AddText($"{warnings.Count} 个 Boss 即将刷新");
                }

                // 最多显示 5 个 Boss 名称
                var details = batch.Take(5).Select(n => n.body);
                builder.AddText(string.Join("\n", details));

                if (batch.Count > 5)
                {
                    builder.AddText($"...等共 {batch.Count} 个");
                }

                builder.AddButton(new ToastButton()
                    .SetContent("查看")
                    .AddArgument("action", "view"));

                builder.Show();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"发送合并通知失败: {ex.Message}");
        }
    }

    public void ShowBossWarning(string bossName, string mapName, int remainingMinutes)
    {
        EnqueueNotification(
            "Boss 即将刷新",
            $"{bossName} ({mapName}) - 还有 {remainingMinutes} 分钟",
            isWarning: true);
    }

    public void ShowBossSpawned(string bossName, string mapName)
    {
        EnqueueNotification(
            "Boss 已刷新",
            $"{bossName} ({mapName})",
            isWarning: false);
    }

    public void ShowNotification(string title, string message)
    {
        // 普通通知不走合并，直接发送
        try
        {
            new ToastContentBuilder()
                .AddText(title)
                .AddText(message)
                .Show();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"显示通知失败: {ex.Message}");
        }
    }

    private void OnNotificationActivated(ToastNotificationActivatedEventArgsCompat e)
    {
        try
        {
            var args = ToastArguments.Parse(e.Argument);
            if (args.TryGetValue("action", out var action) && action == "view")
            {
                var mainWindow = App.GetMainWindow();
                if (mainWindow?.AppWindow != null)
                {
                    mainWindow.AppWindow.Show();
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"处理通知激活失败: {ex.Message}");
        }
    }
}
