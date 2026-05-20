using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using C9Timer.Models;
using System.Collections.ObjectModel;

namespace C9Timer.Dialogs;

public sealed partial class MapManagerDialog : ContentDialog
{
    private readonly ObservableCollection<Map> _maps;
    private List<Boss> _bosses = new();

    public MapManagerDialog(List<Map> maps)
    {
        this.InitializeComponent();
        
        // 应用当前主题
        this.RequestedTheme = App.CurrentTheme;
        
        _maps = new ObservableCollection<Map>(maps.OrderBy(m => m.SortOrder));
        MapsListView.ItemsSource = _maps;
        
        // 加载BOSS数据用于关联检查
        _ = LoadBossesAsync();
    }

    private async Task LoadBossesAsync()
    {
        _bosses = await App.DataService.LoadBossesAsync();
    }

    private void ConfirmAddMap_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(AddMapNameBox.Text)) return;

        var newMap = new Map
        {
            Id = Guid.NewGuid().ToString(),
            Name = AddMapNameBox.Text.Trim(),
            SortOrder = _maps.Count + 1
        };
        _maps.Add(newMap);
        _ = SaveMapsAsync();
        
        AddMapNameBox.Text = string.Empty;
        AddMapFlyout.Hide();
    }

    private void CancelAddMap_Click(object sender, RoutedEventArgs e)
    {
        AddMapNameBox.Text = string.Empty;
        AddMapFlyout.Hide();
    }

    private async void ConfirmEditMap_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is Map map)
        {
            // 从按钮向上查找TextBox
            var textBox = FindSiblingTextBox(button);
            
            if (textBox != null && !string.IsNullOrWhiteSpace(textBox.Text))
            {
                map.Name = textBox.Text.Trim();
                await SaveMapsAsync();
                RefreshList();
            }

            // 关闭Flyout - 通过查找父级Flyout
            CloseFlyoutFromButton(button);
        }
    }

    private static TextBox? FindSiblingTextBox(DependencyObject element)
    {
        // 向上查找StackPanel父级
        var parent = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(element);
        while (parent != null)
        {
            if (parent is StackPanel panel)
            {
                // 在StackPanel中查找TextBox
                foreach (var child in panel.Children)
                {
                    if (child is TextBox textBox)
                    {
                        return textBox;
                    }
                    if (child is StackPanel innerPanel)
                    {
                        foreach (var innerChild in innerPanel.Children)
                        {
                            if (innerChild is TextBox innerTextBox)
                            {
                                return innerTextBox;
                            }
                        }
                    }
                }
            }
            parent = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(parent);
        }
        return null;
    }

    private static void CloseFlyoutFromButton(Button button)
    {
        // 向上查找FlyoutPresenter然后关闭
        var parent = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(button);
        while (parent != null)
        {
            if (parent is FlyoutPresenter presenter)
            {
                // 找到Flyout的Popup并关闭
                var popup = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(presenter);
                if (popup is Microsoft.UI.Xaml.Controls.Primitives.Popup p)
                {
                    p.IsOpen = false;
                }
                break;
            }
            parent = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(parent);
        }
    }

    private async void DeleteMap_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is Map map)
        {
            // 检查是否有BOSS关联此地图
            var relatedBosses = _bosses.Where(b => b.MapId == map.Id).ToList();
            
            if (relatedBosses.Count > 0)
            {
                // 显示警告信息
                var warningInfo = new InfoBar
                {
                    Title = "无法删除",
                    Message = $"有 {relatedBosses.Count} 个BOSS关联此地图，请先修改或删除这些BOSS。",
                    Severity = InfoBarSeverity.Warning,
                    IsOpen = true
                };
                
                var warningDialog = new ContentDialog
                {
                    Title = "删除失败",
                    Content = $"地图「{map.Name}」有 {relatedBosses.Count} 个关联的BOSS：\n\n" +
                              string.Join("\n", relatedBosses.Take(5).Select(b => $"• {b.Name}")) +
                              (relatedBosses.Count > 5 ? $"\n... 等共 {relatedBosses.Count} 个" : "") +
                              "\n\n请先修改或删除这些BOSS后再删除地图。",
                    CloseButtonText = "知道了",
                    XamlRoot = this.XamlRoot,
                    RequestedTheme = App.CurrentTheme
                };
                await warningDialog.ShowAsync();
                return;
            }

            // 无关联，确认删除
            var confirmDialog = new ContentDialog
            {
                Title = "确认删除",
                Content = $"确定要删除地图「{map.Name}」吗？",
                PrimaryButtonText = "删除",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = this.XamlRoot,
                RequestedTheme = App.CurrentTheme
            };

            var result = await confirmDialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                _maps.Remove(map);
                UpdateSortOrder();
                await SaveMapsAsync();
            }
        }
    }

    private async void ResetMaps_Click(object sender, RoutedEventArgs e)
    {
        // 检查是否有BOSS数据
        if (_bosses.Count > 0)
        {
            var confirmDialog = new ContentDialog
            {
                Title = "确认恢复默认",
                Content = "恢复默认地图配置可能导致现有BOSS的地图关联失效。\n\n确定要继续吗？",
                PrimaryButtonText = "恢复",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = this.XamlRoot,
                RequestedTheme = App.CurrentTheme
            };

            var result = await confirmDialog.ShowAsync();
            if (result != ContentDialogResult.Primary) return;
        }

        await App.DataService.ResetMapsToDefaultAsync();
        var maps = await App.DataService.LoadMapsAsync();
        _maps.Clear();
        foreach (var map in maps.OrderBy(m => m.SortOrder))
        {
            _maps.Add(map);
        }
    }

    private void UpdateSortOrder()
    {
        for (int i = 0; i < _maps.Count; i++)
        {
            _maps[i].SortOrder = i + 1;
        }
    }

    private async Task SaveMapsAsync()
    {
        await App.DataService.SaveMapsAsync(_maps.ToList());
        // 同步刷新 BossListViewModel 的地图数据
        await App.BossListViewModel.RefreshMapsAsync();
    }

    private void RefreshList()
    {
        MapsListView.ItemsSource = null;
        MapsListView.ItemsSource = _maps;
    }
}
