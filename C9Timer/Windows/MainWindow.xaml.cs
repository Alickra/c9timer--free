using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using C9Timer.Views;
using C9Timer.Services;
using WinRT.Interop;
using Windows.UI;
using Windows.Graphics;
using System.Runtime.InteropServices;

namespace C9Timer.Windows;

public sealed partial class MainWindow : Window
{
    private AppWindow _appWindow;
    private IntPtr _hWnd;
    
    /// <summary>
    /// 是否正在强制退出（托盘退出时设为 true，跳过关闭拦截）
    /// </summary>
    public bool IsForceClosing { get; set; }

    // 最小窗口尺寸（确保所有组件正常显示）
    private const int MinWidth = 1024;
    private const int MinHeight = 720;

    // Win32 API 常量和方法
    private const int WM_GETMINMAXINFO = 0x0024;
    private const int WM_NCHITTEST = 0x0084;
    private const int HTCLIENT = 1;
    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    private WndProcDelegate? _newWndProc;
    private IntPtr _oldWndProc;

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll")]
    private static extern IntPtr CallWindowProc(IntPtr lpPrevWndFunc, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern int GetDpiForWindow(IntPtr hWnd);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int x, y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    public MainWindow()
    {
        this.InitializeComponent();
        
        // 获取窗口句柄
        _hWnd = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(_hWnd);
        _appWindow = AppWindow.GetFromWindowId(windowId);
        
        // 设置窗口尺寸（略大于最小尺寸）
        _appWindow.Resize(new SizeInt32(1100, 780));
        
        // 设置最小窗口尺寸
        SetupMinSize();
        
        // 设置自定义标题栏
        SetupTitleBar();
        
        // 监听主题变化
        RootGrid.ActualThemeChanged += RootGrid_ActualThemeChanged;
        
        // 拦截窗口关闭事件
        _appWindow.Closing += AppWindow_Closing;

        // 监听登录状态变化
        App.AuthService.LoginStateChanged += (s, e) =>
        {
            DispatcherQueue.TryEnqueue(UpdateAccountNavItem);
        };
    }

    private void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        // 强制退出时不拦截
        if (IsForceClosing) return;
        
        // 始终最小化到托盘
        args.Cancel = true;
        _appWindow.Hide();
    }

    private void SetupMinSize()
    {
        _newWndProc = new WndProcDelegate(WndProc);
        _oldWndProc = SetWindowLongPtr(_hWnd, -4, Marshal.GetFunctionPointerForDelegate(_newWndProc));
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_GETMINMAXINFO)
        {
            var dpi = GetDpiForWindow(_hWnd);
            var scale = dpi / 96.0;
            var info = Marshal.PtrToStructure<MINMAXINFO>(lParam);
            info.ptMinTrackSize.x = (int)(MinWidth * scale);
            info.ptMinTrackSize.y = (int)(MinHeight * scale);
            Marshal.StructureToPtr(info, lParam, false);
            return IntPtr.Zero;
        }
        return CallWindowProc(_oldWndProc, hWnd, msg, wParam, lParam);
    }

    private void SetupTitleBar()
    {
        // 扩展内容到标题栏区域
        ExtendsContentIntoTitleBar = true;
        
        // 设置自定义标题栏区域
        SetTitleBar(AppTitleBar);
        
        // 设置标题栏按钮颜色
        UpdateTitleBarColors();
    }

    private void UpdateTitleBarColors()
    {
        if (_appWindow.TitleBar != null)
        {
            var titleBar = _appWindow.TitleBar;
            
            // 根据当前主题设置颜色
            if (RootGrid.ActualTheme == ElementTheme.Dark)
            {
                titleBar.ButtonForegroundColor = Colors.White;
                titleBar.ButtonHoverForegroundColor = Colors.White;
                titleBar.ButtonHoverBackgroundColor = Color.FromArgb(30, 255, 255, 255);
                titleBar.ButtonPressedBackgroundColor = Color.FromArgb(50, 255, 255, 255);
                titleBar.ButtonInactiveForegroundColor = Colors.Gray;
            }
            else
            {
                titleBar.ButtonForegroundColor = Colors.Black;
                titleBar.ButtonHoverForegroundColor = Colors.Black;
                titleBar.ButtonHoverBackgroundColor = Color.FromArgb(30, 0, 0, 0);
                titleBar.ButtonPressedBackgroundColor = Color.FromArgb(50, 0, 0, 0);
                titleBar.ButtonInactiveForegroundColor = Colors.Gray;
            }
            
            // 透明背景
            titleBar.BackgroundColor = Colors.Transparent;
            titleBar.InactiveBackgroundColor = Colors.Transparent;
            titleBar.ButtonBackgroundColor = Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        }
    }

    private void RootGrid_ActualThemeChanged(FrameworkElement sender, object args)
    {
        UpdateTitleBarColors();
    }

    private async void NavView_Loaded(object sender, RoutedEventArgs e)
    {
        // 默认选中第一项，立即导航到页面（不等数据加载）
        NavView.SelectedItem = NavView.MenuItems[0];
        ContentFrame.Navigate(typeof(BossListPage));
        
        try
        {
            // 页面已显示，后台加载数据（逐条填充，带滑入动画）
            await App.MainViewModel.InitializeAsync();
            await App.BossListViewModel.InitializeAsync();
        }
        catch (Exception ex)
        {
            CrashLogger.Log("MainWindow.NavView_Loaded", ex);
        }
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is NavigationViewItem item)
        {
            var tag = item.Tag?.ToString();
            var transitionInfo = new EntranceNavigationTransitionInfo();
            switch (tag)
            {
                case "BossList":
                    ContentFrame.Navigate(typeof(BossListPage), null, transitionInfo);
                    break;
                case "Room":
                    ContentFrame.Navigate(typeof(RoomPage), null, transitionInfo);
                    break;
                case "Statistics":
                    ContentFrame.Navigate(typeof(StatisticsPage), null, transitionInfo);
                    break;
                case "Leaderboard":
                    ContentFrame.Navigate(typeof(LeaderboardPage), null, transitionInfo);
                    break;
                case "Forum":
                    ContentFrame.Navigate(typeof(ForumPage), null, transitionInfo);
                    break;
                case "Login":
                    ContentFrame.Navigate(typeof(LoginPage), null, transitionInfo);
                    break;
                case "Settings":
                    ContentFrame.Navigate(typeof(SettingsPage), null, transitionInfo);
                    break;
            }
        }
    }

    private void UpdateAccountNavItem()
    {
        if (App.AuthService.IsLoggedIn)
        {
            AccountNavItem.Content = App.AuthService.CurrentUser?.Username ?? "账号";
        }
        else
        {
            AccountNavItem.Content = "账号";
        }
    }
}
