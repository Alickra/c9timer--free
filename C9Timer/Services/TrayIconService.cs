using H.NotifyIcon;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using C9Timer.Windows;
using System.Diagnostics;
using Windows.UI.ViewManagement;

namespace C9Timer.Services;

/// <summary>
/// 系统托盘图标服务
/// </summary>
public class TrayIconService : IDisposable
{
    private TaskbarIcon? _trayIcon;
    private Window? _mainWindow;
    private bool _disposed;
    private readonly UISettings _uiSettings = new();

    public void Initialize(Window mainWindow)
    {
        if (_trayIcon != null)
            return;

        _mainWindow = mainWindow;

        _trayIcon = new TaskbarIcon
        {
            ToolTipText = "C9 Timer - Boss 计时器"
        };

        // 根据系统主题设置图标
        UpdateIconForTheme();

        // 监听系统主题变化
        _uiSettings.ColorValuesChanged += (sender, args) =>
        {
            // 在 UI 线程上更新图标
            _mainWindow?.DispatcherQueue.TryEnqueue(() => UpdateIconForTheme());
        };

        // 左键单击显示主窗口
        _trayIcon.LeftClickCommand = new RelayCommand(ShowMainWindow);
        
        // 创建右键菜单（H.NotifyIcon 默认 PopupMenu 模式只触发 Command，不触发 Click）
        var contextMenu = new MenuFlyout();
        
        var showItem = new MenuFlyoutItem 
        { 
            Text = "显示主窗口",
            Command = new RelayCommand(ShowMainWindow)
        };
        contextMenu.Items.Add(showItem);
        
        contextMenu.Items.Add(new MenuFlyoutSeparator());
        
        var exitItem = new MenuFlyoutItem 
        { 
            Text = "退出",
            Command = new RelayCommand(ExitApplication)
        };
        contextMenu.Items.Add(exitItem);
        
        _trayIcon.ContextFlyout = contextMenu;
    }

    /// <summary>
    /// 根据系统主题更新图标
    /// </summary>
    private void UpdateIconForTheme()
    {
        if (_trayIcon == null)
            return;

        try
        {
            // 检测系统是否使用深色主题
            var backgroundColor = _uiSettings.GetColorValue(UIColorType.Background);
            var isDarkTheme = backgroundColor.R < 128 && backgroundColor.G < 128 && backgroundColor.B < 128;

            // 根据主题设置图标颜色
            // 深色主题: 白色背景 + 品牌色文字
            // 浅色主题: 品牌色背景 + 白色文字
            _trayIcon.IconSource = new GeneratedIconSource
            {
                Text = "C9",
                Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                    isDarkTheme 
                        ? Microsoft.UI.ColorHelper.FromArgb(255, 81, 43, 212)  // 深色主题用品牌色
                        : Microsoft.UI.Colors.White),  // 浅色主题用白色
                FontSize = 32,
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                    isDarkTheme 
                        ? Microsoft.UI.Colors.White  // 深色主题用白色背景
                        : Microsoft.UI.ColorHelper.FromArgb(255, 81, 43, 212))  // 浅色主题用品牌色背景
            };

            Debug.WriteLine($"托盘图标已更新为 {(isDarkTheme ? "深色" : "浅色")} 主题");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"更新托盘图标主题失败: {ex.Message}");
        }
    }

    private class RelayCommand : System.Windows.Input.ICommand
    {
        private readonly Action _execute;

        public RelayCommand(Action execute)
        {
            _execute = execute;
        }

        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => _execute();
    }

    private void ShowMainWindow()
    {
        try
        {
            if (_mainWindow?.AppWindow != null)
            {
                _mainWindow.AppWindow.Show();
                _mainWindow.Activate();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"显示主窗口失败: {ex.Message}");
        }
    }

    private void ExitApplication()
    {
        try
        {
            _trayIcon?.Dispose();
            _trayIcon = null;
        }
        catch { }

        try
        {
            var mainWindow = _mainWindow as MainWindow;
            if (mainWindow != null)
            {
                mainWindow.IsForceClosing = true;
                mainWindow.Close();
            }
        }
        catch { }

        Environment.Exit(0);
    }

    public void Show()
    {
        if (_trayIcon == null && _mainWindow != null)
        {
            // 如果之前被 Hide() 销毁了，重新初始化
            Initialize(_mainWindow);
        }
        _trayIcon?.ForceCreate();
    }

    public void Hide()
    {
        _trayIcon?.Dispose();
        _trayIcon = null;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _trayIcon?.Dispose();
        _disposed = true;
        GC.SuppressFinalize(this);
    }
}
