using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using C9Timer.ViewModels;
using C9Timer.Models;
using C9Timer.Dialogs;
using Windows.UI;

namespace C9Timer.Views;

public sealed partial class SettingsPage : Page
{
    public SettingsViewModel ViewModel => App.SettingsViewModel;
    private bool _isLoadingSettings = true;

    public SettingsPage()
    {
        this.InitializeComponent();
        this.Loaded += SettingsPage_Loaded;
    }

    private async void SettingsPage_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadSettingsAsync();
    }

    private async Task LoadSettingsAsync()
    {
        _isLoadingSettings = true;
        try
        {
            // SettingsViewModel 已在 App.OnLaunched 中初始化，
            // 但如果从设置页返回后再次进入，需要刷新数据
            await ViewModel.InitializeAsync();

        var settings = ViewModel.Settings;

        // 外观
        SelectComboBoxByTag(ThemeComboBox, settings.Appearance.Theme);
        SelectComboBoxByTag(LanguageComboBox, settings.Appearance.Language);

        // 提醒
        WarningTimeBox.Value = settings.Notification.WarningTime;
        SoundEnabledSwitch.IsOn = settings.Notification.SoundEnabled;
        VolumeSlider.Value = settings.Notification.Volume;

        // 悬浮窗
        OverlayEnabledSwitch.IsOn = settings.Overlay.Enabled;
        OverlayOpacitySlider.Value = settings.Overlay.Opacity;
        OverlayAlwaysOnTopSwitch.IsOn = settings.Overlay.AlwaysOnTop;

        // 热键
        HotkeyShowHideMainBox.Text = settings.Hotkeys.ShowHideMain;
        HotkeyShowHideOverlayBox.Text = settings.Hotkeys.ShowHideOverlay;
        HotkeyPrevMapBox.Text = settings.Hotkeys.PrevMap;
        HotkeyNextMapBox.Text = settings.Hotkeys.NextMap;
        HotkeyPrevBossBox.Text = settings.Hotkeys.PrevBoss;
        HotkeyNextBossBox.Text = settings.Hotkeys.NextBoss;
        HotkeyKillSelectedBossBox.Text = settings.Hotkeys.KillSelectedBoss;

        // 通用
        StartWithSystemSwitch.IsOn = settings.General.StartWithSystem;

        // 日志监听
        LogWatcherEnabledSwitch.IsOn = settings.LogWatcher.Enabled;
        LogDirectoryBox.Text = settings.LogWatcher.LogDirectory;
        ProcessNameBox.Text = string.IsNullOrEmpty(settings.LogWatcher.ProcessName) 
            ? "javaw.exe" : settings.LogWatcher.ProcessName;
        UpdateLogWatcherStatus();

        // 等级列表
        LevelsListView.ItemsSource = ViewModel.Levels;

        }
        finally
        {
            _isLoadingSettings = false;
        }
    }

    private void SelectComboBoxByTag(ComboBox comboBox, string tag)
    {
        foreach (ComboBoxItem item in comboBox.Items)
        {
            if (item.Tag?.ToString() == tag)
            {
                comboBox.SelectedItem = item;
                break;
            }
        }
    }

    private async void ThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoadingSettings) return;
        if (ThemeComboBox.SelectedItem is ComboBoxItem item && item.Tag is string theme)
        {
            ViewModel.Settings.Appearance.Theme = theme;
            await ViewModel.SaveSettingsCommand.ExecuteAsync(null);
            
            // 应用主题
            App.ApplyTheme(theme);
        }
    }

    private async void LanguageComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoadingSettings) return;
        if (LanguageComboBox.SelectedItem is ComboBoxItem item && item.Tag is string language)
        {
            ViewModel.Settings.Appearance.Language = language;
            await ViewModel.SaveSettingsCommand.ExecuteAsync(null);
        }
    }

    private async void WarningTimeBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_isLoadingSettings) return;
        if (!double.IsNaN(args.NewValue))
        {
            ViewModel.Settings.Notification.WarningTime = (int)args.NewValue;
            await ViewModel.SaveSettingsCommand.ExecuteAsync(null);
        }
    }

    private async void SoundEnabledSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isLoadingSettings) return;
        ViewModel.Settings.Notification.SoundEnabled = SoundEnabledSwitch.IsOn;
        await ViewModel.SaveSettingsCommand.ExecuteAsync(null);
    }

    private async void VolumeSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_isLoadingSettings) return;
        ViewModel.Settings.Notification.Volume = (int)e.NewValue;
        await ViewModel.SaveSettingsCommand.ExecuteAsync(null);
    }

    private async void OverlayEnabledSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isLoadingSettings) return;
        ViewModel.Settings.Overlay.Enabled = OverlayEnabledSwitch.IsOn;
        await ViewModel.SaveSettingsCommand.ExecuteAsync(null);
        
        // 控制悬浮窗显示/隐藏
        if (OverlayEnabledSwitch.IsOn)
        {
            App.ShowOverlay();
        }
        else
        {
            App.HideOverlay();
        }
    }

    private async void OverlayOpacitySlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_isLoadingSettings) return;
        ViewModel.Settings.Overlay.Opacity = (int)e.NewValue;
        await ViewModel.SaveSettingsCommand.ExecuteAsync(null);
        
        // 更新悬浮窗透明度
        var overlay = App.GetOverlayWindow();
        overlay?.SetOpacity((int)e.NewValue);
    }

    private async void OverlayAlwaysOnTopSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isLoadingSettings) return;
        ViewModel.Settings.Overlay.AlwaysOnTop = OverlayAlwaysOnTopSwitch.IsOn;
        await ViewModel.SaveSettingsCommand.ExecuteAsync(null);
        
        // 更新悬浮窗置顶状态
        var overlay = App.GetOverlayWindow();
        overlay?.SetAlwaysOnTop(OverlayAlwaysOnTopSwitch.IsOn);
    }

    private async void StartWithSystemSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isLoadingSettings) return;
        var enabled = StartWithSystemSwitch.IsOn;
        ViewModel.Settings.General.StartWithSystem = enabled;
        
        // 设置开机启动
        var success = Services.StartupManager.SetStartup(enabled);
        
        if (!success)
        {
            // 如果设置失败，恢复开关状态
            StartWithSystemSwitch.IsOn = !enabled;
            ViewModel.Settings.General.StartWithSystem = !enabled;
            
            var dialog = new ContentDialog
            {
                Title = "设置失败",
                Content = "无法设置开机启动，请检查应用权限。",
                CloseButtonText = "确定",
                XamlRoot = this.XamlRoot,
                RequestedTheme = App.CurrentTheme
            };
            await dialog.ShowAsync();
            return;
        }
        
        await ViewModel.SaveSettingsCommand.ExecuteAsync(null);
    }

    private async void HotkeyBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            // 恢复正常样式
            textBox.BorderBrush = null;
        }
    }

    private void HotkeyBox_GotFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            // 高亮提示用户正在录入
            textBox.BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.DodgerBlue);
        }
    }

    private async void HotkeyBox_PreviewKeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (sender is not TextBox textBox || textBox.Tag is not string hotkeyName)
            return;

        e.Handled = true; // 阻止默认输入行为

        var key = e.Key;

        // 忽略单独的修饰键按下
        if (key == global::Windows.System.VirtualKey.Control ||
            key == global::Windows.System.VirtualKey.Shift ||
            key == global::Windows.System.VirtualKey.Menu ||
            key == global::Windows.System.VirtualKey.LeftControl ||
            key == global::Windows.System.VirtualKey.RightControl ||
            key == global::Windows.System.VirtualKey.LeftShift ||
            key == global::Windows.System.VirtualKey.RightShift ||
            key == global::Windows.System.VirtualKey.LeftMenu ||
            key == global::Windows.System.VirtualKey.RightMenu ||
            key == global::Windows.System.VirtualKey.LeftWindows ||
            key == global::Windows.System.VirtualKey.RightWindows)
        {
            return;
        }

        // 构建热键字符串
        var parts = new List<string>();
        var ctrlState = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(global::Windows.System.VirtualKey.Control);
        var shiftState = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(global::Windows.System.VirtualKey.Shift);
        var altState = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(global::Windows.System.VirtualKey.Menu);

        if (ctrlState.HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down))
            parts.Add("Ctrl");
        if (shiftState.HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down))
            parts.Add("Shift");
        if (altState.HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down))
            parts.Add("Alt");

        // 转换按键名称
        var keyName = key switch
        {
            global::Windows.System.VirtualKey.Up => "Up",
            global::Windows.System.VirtualKey.Down => "Down",
            global::Windows.System.VirtualKey.Left => "Left",
            global::Windows.System.VirtualKey.Right => "Right",
            global::Windows.System.VirtualKey.Enter => "Enter",
            global::Windows.System.VirtualKey.Escape => "Escape",
            global::Windows.System.VirtualKey.Space => "Space",
            global::Windows.System.VirtualKey.Tab => "Tab",
            global::Windows.System.VirtualKey.Back => "Backspace",
            global::Windows.System.VirtualKey.Delete => "Delete",
            global::Windows.System.VirtualKey.Home => "Home",
            global::Windows.System.VirtualKey.End => "End",
            global::Windows.System.VirtualKey.PageUp => "PageUp",
            global::Windows.System.VirtualKey.PageDown => "PageDown",
            >= global::Windows.System.VirtualKey.F1 and <= global::Windows.System.VirtualKey.F24 => key.ToString(),
            >= global::Windows.System.VirtualKey.Number0 and <= global::Windows.System.VirtualKey.Number9 =>
                ((char)('0' + (key - global::Windows.System.VirtualKey.Number0))).ToString(),
            >= global::Windows.System.VirtualKey.A and <= global::Windows.System.VirtualKey.Z => key.ToString(),
            _ => key.ToString()
        };

        parts.Add(keyName);
        var hotkeyStr = string.Join("+", parts);

        textBox.Text = hotkeyStr;

        // 保存到设置
        switch (hotkeyName)
        {
            case "showHideMain":
                ViewModel.Settings.Hotkeys.ShowHideMain = hotkeyStr;
                break;
            case "showHideOverlay":
                ViewModel.Settings.Hotkeys.ShowHideOverlay = hotkeyStr;
                break;
            case "prevMap":
                ViewModel.Settings.Hotkeys.PrevMap = hotkeyStr;
                break;
            case "nextMap":
                ViewModel.Settings.Hotkeys.NextMap = hotkeyStr;
                break;
            case "prevBoss":
                ViewModel.Settings.Hotkeys.PrevBoss = hotkeyStr;
                break;
            case "nextBoss":
                ViewModel.Settings.Hotkeys.NextBoss = hotkeyStr;
                break;
            case "killSelectedBoss":
                ViewModel.Settings.Hotkeys.KillSelectedBoss = hotkeyStr;
                break;
        }
        await ViewModel.SaveSettingsCommand.ExecuteAsync(null);
    }

    private async void ClearHotkey_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not string hotkeyName)
            return;

        var textBox = hotkeyName switch
        {
            "showHideMain" => HotkeyShowHideMainBox,
            "showHideOverlay" => HotkeyShowHideOverlayBox,
            "prevMap" => HotkeyPrevMapBox,
            "nextMap" => HotkeyNextMapBox,
            "prevBoss" => HotkeyPrevBossBox,
            "nextBoss" => HotkeyNextBossBox,
            "killSelectedBoss" => HotkeyKillSelectedBossBox,
            _ => null
        };

        if (textBox != null)
            textBox.Text = string.Empty;

        switch (hotkeyName)
        {
            case "showHideMain":
                ViewModel.Settings.Hotkeys.ShowHideMain = string.Empty;
                break;
            case "showHideOverlay":
                ViewModel.Settings.Hotkeys.ShowHideOverlay = string.Empty;
                break;
            case "prevMap":
                ViewModel.Settings.Hotkeys.PrevMap = string.Empty;
                break;
            case "nextMap":
                ViewModel.Settings.Hotkeys.NextMap = string.Empty;
                break;
            case "prevBoss":
                ViewModel.Settings.Hotkeys.PrevBoss = string.Empty;
                break;
            case "nextBoss":
                ViewModel.Settings.Hotkeys.NextBoss = string.Empty;
                break;
            case "killSelectedBoss":
                ViewModel.Settings.Hotkeys.KillSelectedBoss = string.Empty;
                break;
        }
        await ViewModel.SaveSettingsCommand.ExecuteAsync(null);
    }

    private async void AddLevel_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new AddEditLevelDialog
        {
            XamlRoot = this.XamlRoot
        };

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary && dialog.Level != null)
        {
            await ViewModel.AddLevelCommand.ExecuteAsync(dialog.Level);
            await RefreshLevelsDisplay();
        }
    }

    private async void EditLevel_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is BossLevel level)
        {
            var dialog = new AddEditLevelDialog(level)
            {
                XamlRoot = this.XamlRoot
            };

            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                await ViewModel.UpdateLevelCommand.ExecuteAsync(level);
                await RefreshLevelsDisplay();
            }
        }
    }

    private async void DeleteLevel_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is BossLevel level)
        {
            // 检查是否有BOSS关联此等级
            var bosses = await App.DataService.LoadBossesAsync();
            var relatedBosses = bosses.Where(b => b.LevelId == level.Id).ToList();
            
            if (relatedBosses.Count > 0)
            {
                // 显示警告，无法删除
                var warningDialog = new ContentDialog
                {
                    Title = "删除失败",
                    Content = $"等级「{level.Name}」有 {relatedBosses.Count} 个关联的BOSS：\n\n" +
                              string.Join("\n", relatedBosses.Take(5).Select(b => $"• {b.Name}")) +
                              (relatedBosses.Count > 5 ? $"\n... 等共 {relatedBosses.Count} 个" : "") +
                              "\n\n请先修改或删除这些BOSS后再删除等级。",
                    CloseButtonText = "知道了",
                    XamlRoot = this.XamlRoot,
                    RequestedTheme = App.CurrentTheme
                };
                await warningDialog.ShowAsync();
                return;
            }

            var confirmDialog = new ContentDialog
            {
                Title = "确认删除",
                Content = $"确定要删除等级「{level.Name}」吗？",
                PrimaryButtonText = "删除",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = this.XamlRoot,
                RequestedTheme = App.CurrentTheme
            };

            var result = await confirmDialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                await ViewModel.DeleteLevelCommand.ExecuteAsync(level);
                await RefreshLevelsDisplay();
            }
        }
    }

    private async void ResetLevels_Click(object sender, RoutedEventArgs e)
    {
        // 检查是否有BOSS数据
        var bosses = await App.DataService.LoadBossesAsync();
        
        string warningMessage = "确定要恢复默认等级配置吗？当前配置将被覆盖。";
        if (bosses.Count > 0)
        {
            warningMessage = "恢复默认等级配置可能导致现有BOSS的等级关联失效。\n\n确定要继续吗？";
        }

        var confirmDialog = new ContentDialog
        {
            Title = "确认恢复默认",
            Content = warningMessage,
            PrimaryButtonText = "恢复",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = this.XamlRoot,
            RequestedTheme = App.CurrentTheme
        };

        var result = await confirmDialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            await ViewModel.ResetLevelsCommand.ExecuteAsync(null);
            await RefreshLevelsDisplay();
        }
    }

    private async Task RefreshLevelsDisplay()
    {
        // 刷新设置页等级列表
        LevelsListView.ItemsSource = null;
        LevelsListView.ItemsSource = ViewModel.Levels;
        
        // 同步刷新 BossListViewModel 的等级数据
        await App.BossListViewModel.RefreshLevelsAsync();
    }

    private async void LogWatcherEnabledSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isLoadingSettings) return;
        ViewModel.Settings.LogWatcher.Enabled = LogWatcherEnabledSwitch.IsOn;
        await ViewModel.SaveSettingsCommand.ExecuteAsync(null);

        if (LogWatcherEnabledSwitch.IsOn)
        {
            if (string.IsNullOrEmpty(ViewModel.Settings.LogWatcher.LogDirectory))
            {
                var dialog = new ContentDialog
                {
                    Title = "提示",
                    Content = "请先设置日志文件目录。",
                    CloseButtonText = "确定",
                    XamlRoot = this.XamlRoot,
                    RequestedTheme = App.CurrentTheme
                };
                await dialog.ShowAsync();
                LogWatcherEnabledSwitch.IsOn = false;
                ViewModel.Settings.LogWatcher.Enabled = false;
                await ViewModel.SaveSettingsCommand.ExecuteAsync(null);
                return;
            }

            App.LogWatcherService.KillDetected -= App.OnLogKillDetectedStatic;
            App.LogWatcherService.KillDetected += App.OnLogKillDetectedStatic;
            App.LogWatcherService.Start(
                ViewModel.Settings.LogWatcher.LogDirectory,
                ViewModel.Settings.LogWatcher.ProcessName);
        }
        else
        {
            App.LogWatcherService.Stop();
        }

        UpdateLogWatcherStatus();
    }

    private async void AutoDetectLogPath_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var paths = Services.GamePathDetector.DetectLogDirectories();
            if (paths.Count == 0)
            {
                var dialog = new ContentDialog
                {
                    Title = "未检测到日志目录",
                    Content = "未能自动检测到游戏日志目录。请确认游戏已安装，或手动浏览选择。",
                    CloseButtonText = "确定",
                    XamlRoot = this.XamlRoot,
                    RequestedTheme = App.CurrentTheme
                };
                await dialog.ShowAsync();
                return;
            }

            if (paths.Count == 1)
            {
                ViewModel.Settings.LogWatcher.LogDirectory = paths[0];
                LogDirectoryBox.Text = paths[0];
                await ViewModel.SaveSettingsCommand.ExecuteAsync(null);
                return;
            }

            var combo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
            foreach (var p in paths) combo.Items.Add(p);
            combo.SelectedIndex = 0;

            var selectDialog = new ContentDialog
            {
                Title = "检测到多个日志目录",
                Content = combo,
                PrimaryButtonText = "选择",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = this.XamlRoot,
                RequestedTheme = App.CurrentTheme
            };

            var result = await selectDialog.ShowAsync();
            if (result == ContentDialogResult.Primary && combo.SelectedItem is string selected)
            {
                ViewModel.Settings.LogWatcher.LogDirectory = selected;
                LogDirectoryBox.Text = selected;
                await ViewModel.SaveSettingsCommand.ExecuteAsync(null);
            }
        }
        catch (Exception ex)
        {
            var errorDialog = new ContentDialog
            {
                Title = "检测失败",
                Content = ex.Message,
                CloseButtonText = "确定",
                XamlRoot = this.XamlRoot,
                RequestedTheme = App.CurrentTheme
            };
            await errorDialog.ShowAsync();
        }
    }

    private async void BrowseLogDirectory_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var mainWindow = App.GetMainWindow();
            if (mainWindow == null) return;

            var picker = new global::Windows.Storage.Pickers.FolderPicker();
            picker.SuggestedStartLocation = global::Windows.Storage.Pickers.PickerLocationId.Desktop;
            picker.FileTypeFilter.Add("*");
            WinRT.Interop.InitializeWithWindow.Initialize(picker,
                WinRT.Interop.WindowNative.GetWindowHandle(mainWindow));

            var folder = await picker.PickSingleFolderAsync();
            if (folder == null) return;

            ViewModel.Settings.LogWatcher.LogDirectory = folder.Path;
            LogDirectoryBox.Text = folder.Path;
            await ViewModel.SaveSettingsCommand.ExecuteAsync(null);
        }
        catch (Exception ex)
        {
            var errorDialog = new ContentDialog
            {
                Title = "选择目录失败",
                Content = ex.Message,
                CloseButtonText = "确定",
                XamlRoot = this.XamlRoot,
                RequestedTheme = App.CurrentTheme
            };
            await errorDialog.ShowAsync();
        }
    }

    private async void ProcessNameBox_LostFocus(object sender, RoutedEventArgs e)
    {
        var value = ProcessNameBox.Text?.Trim();
        if (string.IsNullOrEmpty(value)) value = "javaw.exe";
        ViewModel.Settings.LogWatcher.ProcessName = value;
        await ViewModel.SaveSettingsCommand.ExecuteAsync(null);
    }


    private void UpdateLogWatcherStatus()
    {
        if (App.LogWatcherService.IsWatching)
        {
            LogWatcherStatusText.Text = App.LogWatcherService.CurrentStatus;
        }
        else
        {
            LogWatcherStatusText.Text = ViewModel.Settings.LogWatcher.Enabled ? "等待启动..." : "未启动";
        }
    }

    private async void Backup_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var mainWindow = App.GetMainWindow();
            if (mainWindow == null) return;

            var picker = new global::Windows.Storage.Pickers.FolderPicker();
            picker.SuggestedStartLocation = global::Windows.Storage.Pickers.PickerLocationId.Desktop;
            picker.FileTypeFilter.Add("*");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, 
                WinRT.Interop.WindowNative.GetWindowHandle(mainWindow));

            var folder = await picker.PickSingleFolderAsync();
            if (folder == null) return;

            var dataPath = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "C9Timer", "Data");
            if (!System.IO.Directory.Exists(dataPath))
            {
                var noDataDialog = new ContentDialog
                {
                    Title = "备份失败",
                    Content = "未找到数据目录，没有可备份的数据。",
                    CloseButtonText = "确定",
                    XamlRoot = this.XamlRoot,
                    RequestedTheme = App.CurrentTheme
                };
                await noDataDialog.ShowAsync();
                return;
            }

            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var backupFolderName = $"C9Timer_Backup_{timestamp}";
            var backupPath = System.IO.Path.Combine(folder.Path, backupFolderName);
            System.IO.Directory.CreateDirectory(backupPath);

            var files = System.IO.Directory.GetFiles(dataPath, "*.json");
            int count = 0;
            foreach (var file in files)
            {
                var fileName = System.IO.Path.GetFileName(file);
                System.IO.File.Copy(file, System.IO.Path.Combine(backupPath, fileName), true);
                count++;
            }

            var dialog = new ContentDialog
            {
                Title = "备份完成",
                Content = $"已备份 {count} 个数据文件到：\n{backupPath}",
                CloseButtonText = "确定",
                XamlRoot = this.XamlRoot,
                RequestedTheme = App.CurrentTheme
            };
            await dialog.ShowAsync();
        }
        catch (Exception ex)
        {
            var errorDialog = new ContentDialog
            {
                Title = "备份失败",
                Content = $"备份过程中出错：{ex.Message}",
                CloseButtonText = "确定",
                XamlRoot = this.XamlRoot,
                RequestedTheme = App.CurrentTheme
            };
            await errorDialog.ShowAsync();
        }
    }

    private void LevelsListView_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.Item is BossLevel level)
        {
            args.RegisterUpdateCallback(UpdateLevelItem);
        }
    }

    private void UpdateLevelItem(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.Item is not BossLevel level) return;

        var container = args.ItemContainer;
        if (container == null) return;

        // 设置颜色
        var colorBorder = FindChildByName<Border>(container, "LevelColorBorder");
        if (colorBorder != null)
        {
            colorBorder.Background = new SolidColorBrush(ParseColor(level.Color));
        }

        // 设置图标
        var iconImage = FindChildByName<Image>(container, "LevelIconImage");
        if (iconImage != null)
        {
            if (!string.IsNullOrEmpty(level.IconPath) && System.IO.File.Exists(level.IconPath))
            {
                try
                {
                    iconImage.Source = new BitmapImage(new Uri(level.IconPath));
                    iconImage.Visibility = Visibility.Visible;
                }
                catch
                {
                    iconImage.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                iconImage.Visibility = Visibility.Collapsed;
            }
        }
    }

    private static T? FindChildByName<T>(DependencyObject parent, string name) where T : FrameworkElement
    {
        int childCount = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < childCount; i++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is T element && element.Name == name)
            {
                return element;
            }
            var result = FindChildByName<T>(child, name);
            if (result != null)
            {
                return result;
            }
        }
        return null;
    }

    private static Color ParseColor(string hex)
    {
        hex = hex.TrimStart('#');
        if (hex.Length == 6)
        {
            return Color.FromArgb(255,
                byte.Parse(hex.Substring(0, 2), System.Globalization.NumberStyles.HexNumber),
                byte.Parse(hex.Substring(2, 2), System.Globalization.NumberStyles.HexNumber),
                byte.Parse(hex.Substring(4, 2), System.Globalization.NumberStyles.HexNumber));
        }
        return Color.FromArgb(255, 128, 128, 128);
    }
}
