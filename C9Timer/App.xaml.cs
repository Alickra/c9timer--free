using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using C9Timer.Services;
using C9Timer.ViewModels;
using C9Timer.Windows;
using System.Runtime.InteropServices;

namespace C9Timer;

public partial class App : Application
{
    private static Mutex? _mutex;
    private const string MutexName = "Global\\C9Timer_SingleInstance_B7E3A1D0";

    private MainWindow? _mainWindow;
    private OverlayWindow? _overlayWindow;
    private TrayIconService? _trayIconService;

    public static IDataService DataService { get; private set; } = null!;
    public static ITimerService TimerService { get; private set; } = null!;
    public static INotificationService NotificationService { get; private set; } = null!;
    public static ILogWatcherService LogWatcherService { get; private set; } = null!;
    public static MainViewModel MainViewModel { get; private set; } = null!;
    public static BossListViewModel BossListViewModel { get; private set; } = null!;
    public static SettingsViewModel SettingsViewModel { get; private set; } = null!;
    public static HotkeyService HotkeyService { get; private set; } = null!;

    public static AuthService AuthService { get; private set; } = null!;
    public static RoomService RoomService { get; private set; } = null!;
    public static LeaderboardService LeaderboardService { get; private set; } = null!;
    public static ForumService ForumService { get; private set; } = null!;
    public static LoginViewModel LoginViewModel { get; private set; } = null!;
    public static RoomViewModel RoomViewModel { get; private set; } = null!;
    public static LeaderboardViewModel LeaderboardViewModel { get; private set; } = null!;
    public static ForumViewModel ForumViewModel { get; private set; } = null!;
    public static UpdateService UpdateService { get; private set; } = null!;

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern IntPtr FindWindow(string? lpClassName, string lpWindowName);

    private const int SW_RESTORE = 9;

    public App()
    {
        this.InitializeComponent();
        
        // 全局未处理异常捕获
        this.UnhandledException += (sender, e) =>
        {
            CrashLogger.Log("App.UnhandledException", e.Exception);
            e.Handled = true;
        };
        
        // 捕获未观察到的 Task 异常
        TaskScheduler.UnobservedTaskException += (sender, e) =>
        {
            CrashLogger.Log("TaskScheduler.UnobservedTaskException", e.Exception);
            e.SetObserved();
        };
        
        // 捕获 AppDomain 未处理异常
        AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
        {
            if (e.ExceptionObject is Exception ex)
                CrashLogger.Log("AppDomain.UnhandledException", ex);
        };
        
        // 初始化服务
        DataService = new DataService();
        NotificationService = new NotificationService();
        TimerService = new TimerService(DataService, NotificationService);
        LogWatcherService = new LogWatcherService();
        HotkeyService = HotkeyService.Instance;
        
        // 初始化 ViewModels
        MainViewModel = new MainViewModel(DataService);
        BossListViewModel = new BossListViewModel(DataService);
        SettingsViewModel = new SettingsViewModel(DataService);

        AuthService = new AuthService();
        RoomService = new RoomService(AuthService);
        LeaderboardService = new LeaderboardService(AuthService);
        ForumService = new ForumService(AuthService);

        LoginViewModel = new LoginViewModel(AuthService);
        RoomViewModel = new RoomViewModel(RoomService, AuthService);
        LeaderboardViewModel = new LeaderboardViewModel(LeaderboardService);
        ForumViewModel = new ForumViewModel(ForumService);
        UpdateService = new UpdateService();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        // 单实例检查
        _mutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            // 已有实例运行，尝试激活已有窗口后退出
            ActivateExistingInstance();
            Environment.Exit(0);
            return;
        }

        // WinUI 3 要求尽快创建并激活窗口，否则应用会无响应
        _mainWindow = new MainWindow();
        _mainWindow.Activate();
        
        try
        {
            // 窗口已显示后，再异步加载设置
            await SettingsViewModel.InitializeAsync();

            _ = AuthService.InitializeAsync();

            // 应用已加载的主题
            ApplyTheme(SettingsViewModel.Settings.Appearance.Theme);
            
            // 启动定时器服务
            TimerService.WarningMinutes = SettingsViewModel.Settings.Notification.WarningTime;
            TimerService.Start();
            
            // 初始化系统托盘
            _trayIconService = new TrayIconService();
            _trayIconService.Initialize(_mainWindow);
            
            // 始终显示托盘图标
            _trayIconService.Show();
            
            // 根据设置决定是否显示悬浮窗
            if (SettingsViewModel.Settings.Overlay.Enabled)
            {
                ShowOverlay();
            }
            
            // 注册热键（使用设置中的配置）
            RegisterHotkeysFromSettings();
            
            // 根据设置启动日志监听
            await StartLogWatcherIfEnabledAsync();

            // 后台检查更新
            _ = CheckForUpdateAsync();
        }
        catch (Exception ex)
        {
            CrashLogger.Log("App.OnLaunched", ex);
        }
    }
    
    private async Task StartLogWatcherIfEnabledAsync()
    {
        var settings = SettingsViewModel.Settings;
        if (settings.LogWatcher.Enabled && !string.IsNullOrEmpty(settings.LogWatcher.LogDirectory))
        {
            LogWatcherService.KillDetected += OnLogKillDetectedStatic;
            LogWatcherService.Start(settings.LogWatcher.LogDirectory, settings.LogWatcher.ProcessName);
        }
    }
    
    internal static async void OnLogKillDetectedStatic(object? sender, LogKillDetectedEventArgs e)
    {
        try
        {
            var bosses = await DataService.LoadBossesAsync();
            
            // 按名称匹配 Boss（模糊匹配：Boss 名称包含魂兽名，或魂兽名包含 Boss 名称）
            var matchedBoss = bosses.FirstOrDefault(b =>
                b.IsEnabled && (
                    b.Name.Contains(e.MonsterName, StringComparison.OrdinalIgnoreCase) ||
                    e.MonsterName.Contains(b.Name, StringComparison.OrdinalIgnoreCase)
                ));
            
            if (matchedBoss != null)
            {
                await TimerService.KillBossAsync(matchedBoss);
                System.Diagnostics.Debug.WriteLine($"[日志监听] 自动击杀: {matchedBoss.Name} (匹配: {e.MonsterName})");
            }
            else
            {
                System.Diagnostics.Debug.WriteLine($"[日志监听] 未匹配到 Boss: {e.YearLevel}年 {e.MonsterName}");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[日志监听] 处理击杀事件失败: {ex.Message}");
        }
    }
    
    private void RegisterHotkeysFromSettings()
    {
        var hotkeys = SettingsViewModel.Settings.Hotkeys;
        
        // 注册显示/隐藏主窗口热键
        if (!string.IsNullOrEmpty(hotkeys.ShowHideMain))
        {
            var (key, modifiers) = ParseHotkeyString(hotkeys.ShowHideMain);
            if (key != global::Windows.System.VirtualKey.None)
            {
                HotkeyService.RegisterHotkey("ToggleMainWindow", key, modifiers, () =>
                {
                    var window = GetMainWindow();
                    if (window?.AppWindow != null)
                    {
                        if (window.AppWindow.IsVisible)
                            window.AppWindow.Hide();
                        else
                            window.AppWindow.Show();
                    }
                });
            }
        }
        
        // 注册显示/隐藏悬浮窗热键
        if (!string.IsNullOrEmpty(hotkeys.ShowHideOverlay))
        {
            var (key, modifiers) = ParseHotkeyString(hotkeys.ShowHideOverlay);
            if (key != global::Windows.System.VirtualKey.None)
            {
                HotkeyService.RegisterHotkey("ToggleOverlay", key, modifiers, ToggleOverlay);
            }
        }
    }

    /// <summary>
    /// 解析热键字符串（如 "Ctrl+Shift+B"）为 VirtualKey 和 VirtualKeyModifiers
    /// </summary>
    private static (global::Windows.System.VirtualKey key, global::Windows.System.VirtualKeyModifiers modifiers) ParseHotkeyString(string hotkeyStr)
    {
        var modifiers = global::Windows.System.VirtualKeyModifiers.None;
        var key = global::Windows.System.VirtualKey.None;
        
        var parts = hotkeyStr.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts)
        {
            switch (part.ToLower())
            {
                case "ctrl":
                case "control":
                    modifiers |= global::Windows.System.VirtualKeyModifiers.Control;
                    break;
                case "shift":
                    modifiers |= global::Windows.System.VirtualKeyModifiers.Shift;
                    break;
                case "alt":
                    modifiers |= global::Windows.System.VirtualKeyModifiers.Menu;
                    break;
                default:
                    if (Enum.TryParse<global::Windows.System.VirtualKey>(part, true, out var vk))
                        key = vk;
                    else if (part.Length == 1 && char.IsLetterOrDigit(part[0]))
                        key = (global::Windows.System.VirtualKey)char.ToUpper(part[0]);
                    break;
            }
        }
        
        return (key, modifiers);
    }

    public static void ApplyTheme(string theme)
    {
        var mainWindow = GetMainWindow();
        if (mainWindow?.Content is FrameworkElement rootElement)
        {
            var elementTheme = theme switch
            {
                "light" => ElementTheme.Light,
                "dark" => ElementTheme.Dark,
                _ => ElementTheme.Default
            };
            rootElement.RequestedTheme = elementTheme;
            
            // 保存当前主题供 ContentDialog 使用
            CurrentTheme = elementTheme;
        }
    }

    /// <summary>
    /// 当前应用主题，供 ContentDialog 等组件使用
    /// </summary>
    public static ElementTheme CurrentTheme { get; private set; } = ElementTheme.Default;

    public static MainWindow? GetMainWindow()
    {
        return ((App)Current)._mainWindow;
    }

    public static OverlayWindow? GetOverlayWindow()
    {
        return ((App)Current)._overlayWindow;
    }

    public static void ShowOverlay()
    {
        var app = (App)Current;
        if (app._overlayWindow == null)
        {
            app._overlayWindow = new OverlayWindow();
        }
        app._overlayWindow.Activate();
    }

    public static void HideOverlay()
    {
        var app = (App)Current;
        // 隐藏而不是关闭，避免每次都重建窗口
        app._overlayWindow?.AppWindow?.Hide();
    }

    public static void ToggleOverlay()
    {
        var app = (App)Current;
        if (app._overlayWindow == null)
        {
            ShowOverlay();
        }
        else if (app._overlayWindow.AppWindow?.IsVisible == true)
        {
            HideOverlay();
        }
        else
        {
            app._overlayWindow.Activate();
        }
    }

    private static async Task CheckForUpdateAsync()
    {
        try
        {
            await Task.Delay(3000);
            var info = await UpdateService.CheckForUpdateAsync();
            if (info == null) return;

            var window = GetMainWindow();
            if (window == null) return;

            window.DispatcherQueue.TryEnqueue(async () =>
            {
                var dialog = new ContentDialog
                {
                    Title = "发现新版本",
                    Content = $"新版本 v{info.Version} 可用\n当前版本 v{UpdateService.CurrentVersion}\n\n{info.Changelog}\n\n是否立即更新？更新将关闭当前程序并安装新版本。",
                    PrimaryButtonText = "立即更新",
                    CloseButtonText = "稍后",
                    DefaultButton = ContentDialogButton.Primary,
                    XamlRoot = window.Content.XamlRoot,
                    RequestedTheme = CurrentTheme,
                };

                if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

                var progressBar = new ProgressBar { Minimum = 0, Maximum = 100, Value = 0, Width = 300 };
                var progressText = new TextBlock
                {
                    Text = "0%",
                    HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Center,
                    Margin = new Thickness(0, 8, 0, 0),
                    FontSize = 13,
                    Opacity = 0.7,
                };
                var progressPanel = new StackPanel();
                progressPanel.Children.Add(progressBar);
                progressPanel.Children.Add(progressText);

                var progressDialog = new ContentDialog
                {
                    Title = "正在下载更新...",
                    Content = progressPanel,
                    XamlRoot = window.Content.XamlRoot,
                    RequestedTheme = CurrentTheme,
                };

                _ = progressDialog.ShowAsync();

                var progress = new Progress<double>(p =>
                {
                    window.DispatcherQueue.TryEnqueue(() =>
                    {
                        var pct = (int)(p * 100);
                        progressBar.Value = pct;
                        progressText.Text = $"{pct}%";
                    });
                });

                var path = await UpdateService.DownloadUpdateAsync(info, progress);
                progressDialog.Hide();

                if (path == null)
                {
                    var errDialog = new ContentDialog
                    {
                        Title = "更新失败",
                        Content = "下载更新文件失败，请稍后重试。",
                        CloseButtonText = "确定",
                        XamlRoot = window.Content.XamlRoot,
                        RequestedTheme = CurrentTheme,
                    };
                    await errDialog.ShowAsync();
                    return;
                }

                UpdateService.LaunchSetupAndExit(path);
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[更新检查] 失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 尝试激活已运行的实例窗口
    /// </summary>
    private static void ActivateExistingInstance()
    {
        try
        {
            // 通过窗口标题查找已有实例的主窗口
            var hWnd = FindWindow(null, "C9 Timer");
            if (hWnd != IntPtr.Zero)
            {
                ShowWindow(hWnd, SW_RESTORE);
                SetForegroundWindow(hWnd);
            }
        }
        catch
        {
            // 激活失败不影响退出逻辑
        }
    }
}
