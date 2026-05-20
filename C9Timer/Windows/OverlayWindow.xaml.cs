using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using C9Timer.ViewModels;
using WinRT.Interop;
using System.Runtime.InteropServices;

namespace C9Timer.Windows;

public sealed partial class OverlayWindow : Window
{
    public OverlayViewModel ViewModel { get; }
    private AppWindow? _appWindow;
    private IntPtr _hwnd;

    public OverlayWindow()
    {
        this.InitializeComponent();
        
        ViewModel = new OverlayViewModel(App.DataService, App.TimerService);
        
        _hwnd = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(_hwnd);
        _appWindow = AppWindow.GetFromWindowId(windowId);

        ConfigureWindow();
        ApplySettings();
        
        this.Content.DoubleTapped += Content_DoubleTapped;
        BossRepeater.ItemsSource = ViewModel.BossStatusList;
        this.Closed += (_, _) => ViewModel.Dispose();
        
        _ = ViewModel.InitializeAsync();
    }

    private void ConfigureWindow()
    {
        if (_appWindow == null) return;
        _appWindow.Resize(new global::Windows.Graphics.SizeInt32(280, 380));
        
        // 使用 WinUI 3 原生自定义标题栏实现拖动
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        
        // 隐藏系统标题栏按钮
        if (_appWindow.TitleBar != null)
        {
            _appWindow.TitleBar.IconShowOptions = IconShowOptions.HideIconAndSystemMenu;
            // 把系统按钮区域设为0，完全用自定义按钮
            _appWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Collapsed;
        }
        
        // 配置窗口样式
        var presenter = _appWindow.Presenter as OverlappedPresenter;
        if (presenter != null)
        {
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsResizable = false;
        }
    }

    private void ApplySettings()
    {
        var settings = App.SettingsViewModel.Settings.Overlay;
        SetOpacity(settings.Opacity);
        if (settings.AlwaysOnTop)
            SetAlwaysOnTop(true);
    }

    public void SetOpacity(int opacity)
    {
        if (this.Content is FrameworkElement root)
        {
            root.Opacity = opacity / 100.0;
        }
    }

    public void SetAlwaysOnTop(bool alwaysOnTop)
    {
        if (_appWindow?.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = alwaysOnTop;
        }
    }

    private void Content_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        var mainWindow = App.GetMainWindow();
        if (mainWindow?.AppWindow != null)
        {
            mainWindow.AppWindow.Show();
            mainWindow.Activate();
        }
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        _appWindow?.Hide();
    }

    private async void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        _appWindow?.Hide();
        App.SettingsViewModel.Settings.Overlay.Enabled = false;
        await App.SettingsViewModel.SaveSettingsCommand.ExecuteAsync(null);
    }
}
