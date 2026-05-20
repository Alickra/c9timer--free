using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Composition;
using C9Timer.ViewModels;
using C9Timer.Models;
using C9Timer.Dialogs;
using C9Timer.Services;
using System.Numerics;

namespace C9Timer.Views;

public sealed partial class BossListPage : Page
{
    public BossListViewModel ViewModel => App.BossListViewModel;
    private ITimerService TimerService => App.TimerService;
    
    // 呼吸动画相关（Composition API，compositor 线程）
    private readonly Dictionary<string, Visual> _breathingVisuals = new();
    private readonly Dictionary<string, BossStatus> _lastBossStatus = new();
    private readonly HashSet<string> _breathingBossIds = new();

    // 元素引用缓存（避免每秒 FindChildByName 遍历视觉树）
    private readonly Dictionary<UIElement, (Border? StatusBar, TextBlock? StatusText, TextBlock? SpawnTimeText, TextBlock? SpawnTimeCenterText, StackPanel? HoverActions, CheckBox? SelectCheckBox)> _elementCache = new();

    // 管理模式
    private bool _isManageMode;
    private readonly HashSet<string> _selectedBossIds = new();
    
    // 入场动画相关
    private readonly HashSet<string> _animatedBossIds = new();
    private readonly HashSet<string> _flatListAnimatedIds = new();
    private bool _isFirstLoad = true;
    private bool _isFlatListFirstLoad = true;
    private int _entranceAnimationIndex;
    
    // Composition 相关
    private Compositor? _compositor;
    
    // 重排序动画：记录每个 Boss 的位置
    private readonly Dictionary<string, global::Windows.Foundation.Point> _previousBossPositions = new();


    private SolidColorBrush GetThemeBrush(string key)
    {
        var themeKey = ActualTheme == ElementTheme.Dark ? "Dark" : "Light";
        var themeDicts = Application.Current.Resources.ThemeDictionaries;
        if (themeDicts.TryGetValue(themeKey, out var dict) && dict is ResourceDictionary rd && rd.TryGetValue(key, out var val))
            return (SolidColorBrush)val;
        return (SolidColorBrush)Application.Current.Resources[key];
    }

    public BossListPage()
    {
        this.InitializeComponent();
        this.Loaded += BossListPage_Loaded;
        this.Unloaded += BossListPage_Unloaded;

        var roomVm = App.RoomViewModel;
        roomVm.PropertyChanged += (s, e) =>
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                if (e.PropertyName is nameof(roomVm.IsInRoom) or nameof(roomVm.RoomName) or nameof(roomVm.Members))
                    UpdateRoomStatusBar();
            });
        };
        UpdateRoomStatusBar();
    }

    private void BossListPage_Loaded(object sender, RoutedEventArgs e)
    {
        LoadFilterComboBoxes();
        
        // 获取 Compositor
        _compositor = ElementCompositionPreview.GetElementVisual(this).Compositor;
        
        // 订阅定时器事件
        TimerService.Tick += TimerService_Tick;
        
        // 订阅 ViewModel 事件
        ViewModel.BeforeReorder += ViewModel_BeforeReorder;
        _isFirstLoad = true;
        _entranceAnimationIndex = 0;
        _animatedBossIds.Clear();
        _flatListAnimatedIds.Clear();
        _breathingBossIds.Clear();
        _previousBossPositions.Clear();
    }

    private void BossListPage_Unloaded(object sender, RoutedEventArgs e)
    {
        // 取消订阅定时器事件
        TimerService.Tick -= TimerService_Tick;
        
        // 取消订阅 ViewModel 事件
        ViewModel.BeforeReorder -= ViewModel_BeforeReorder;
        
        // 停止所有呼吸动画
        foreach (var visual in _breathingVisuals.Values)
        {
            visual.StopAnimation("Opacity");
            visual.Opacity = 1f;
        }
        _breathingVisuals.Clear();
        _lastBossStatus.Clear();
        _animatedBossIds.Clear();
        _flatListAnimatedIds.Clear();
        _breathingBossIds.Clear();
        _elementCache.Clear();
        _previousBossPositions.Clear();
    }

    private void ViewModel_BeforeReorder(object? sender, EventArgs e)
    {
        RecordCurrentPositions();

        foreach (var visual in _breathingVisuals.Values)
        {
            visual.StopAnimation("Opacity");
            visual.Opacity = 1f;
        }
        _breathingVisuals.Clear();
        _breathingBossIds.Clear();
        _lastBossStatus.Clear();
        _elementCache.Clear();
        _entranceAnimationIndex = 0;
    }

    /// <summary>
    /// 记录当前所有可见元素的位置（在排序前调用）
    /// </summary>
    private void RecordCurrentPositions()
    {
        _previousBossPositions.Clear();
        if (_compositor == null || FlatBossRepeater == null) return;

        for (int i = 0; i < ViewModel.Bosses.Count; i++)
        {
            var element = FlatBossRepeater.TryGetElement(i);
            if (element is UIElement uiElement)
            {
                var transform = uiElement.TransformToVisual(FlatBossRepeater);
                var point = transform.TransformPoint(new global::Windows.Foundation.Point(0, 0));
                var boss = ViewModel.Bosses[i];
                _previousBossPositions[boss.Id] = point;
            }
        }
    }

    /// <summary>
    /// ItemsRepeater 元素索引变化事件 - 用于播放重排序动画
    /// </summary>
    private void FlatBossRepeater_ElementIndexChanged(
        ItemsRepeater sender, ItemsRepeaterElementIndexChangedEventArgs args)
    {
        if (_compositor == null || _isFlatListFirstLoad) return;

        var element = sender.TryGetElement(args.NewIndex);
        if (element == null || args.NewIndex >= ViewModel.Bosses.Count) return;

        var boss = ViewModel.Bosses[args.NewIndex];
        if (_previousBossPositions.TryGetValue(boss.Id, out var oldPoint))
        {
            var transform = element.TransformToVisual(FlatBossRepeater);
            var newPoint = transform.TransformPoint(new global::Windows.Foundation.Point(0, 0));
            var deltaY = (float)(oldPoint.Y - newPoint.Y);

            if (Math.Abs(deltaY) > 1)
            {
                var visual = ElementCompositionPreview.GetElementVisual(element);
                PlayReorderAnimation(visual, deltaY);
            }
        }
    }

    /// <summary>
    /// 播放重排序动画（位移）
    /// </summary>
    private void PlayReorderAnimation(Visual visual, float deltaY)
    {
        if (_compositor == null) return;

        var animation = _compositor.CreateVector3KeyFrameAnimation();
        animation.InsertKeyFrame(0f, new Vector3(0, deltaY, 0));
        var easing = _compositor.CreateCubicBezierEasingFunction(
            new Vector2(0.25f, 0.1f),
            new Vector2(0.25f, 1.0f));
        animation.InsertKeyFrame(1f, Vector3.Zero, easing);
        animation.Duration = TimeSpan.FromMilliseconds(350);
        visual.StartAnimation("Offset", animation);
    }

    /// <summary>
    /// ItemsRepeater 元素准备事件 - 用于入场动画和状态更新
    /// </summary>
    private void FlatBossRepeater_ElementPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
    {
        if (args.Element is FrameworkElement element)
        {
            if (args.Index < ViewModel.Bosses.Count)
            {
                var boss = ViewModel.Bosses[args.Index];

                if (_isFlatListFirstLoad || !_flatListAnimatedIds.Contains(boss.Id))
                {
                    _flatListAnimatedIds.Add(boss.Id);
                    PlayEntranceAnimation(element);
                }

                UpdateBossItemUI(element, boss);
            }
        }

        if (_isFlatListFirstLoad)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                _isFlatListFirstLoad = false;
                _entranceAnimationIndex = 0;
                foreach (var b in ViewModel.Bosses)
                    _flatListAnimatedIds.Add(b.Id);
            });
        }
    }

    private void FlatBossRepeater_ElementClearing(ItemsRepeater sender, ItemsRepeaterElementClearingEventArgs args)
    {
        if (args.Element is UIElement element)
        {
            _elementCache.Remove(element);
        }
    }

    private void TimerService_Tick(object? sender, EventArgs e)
    {
        // 在 UI 线程更新界面
        DispatcherQueue.TryEnqueue(() =>
        {
            RefreshAllBossStatus();
        });
    }

    private void RefreshAllBossStatus()
    {
        // 更新平铺列表
        if (FlatListScrollViewer.Visibility == Visibility.Visible)
        {
            for (int i = 0; i < ViewModel.Bosses.Count; i++)
            {
                var element = FlatBossRepeater.TryGetElement(i);
                if (element != null)
                {
                    UpdateBossItemUI(element, ViewModel.Bosses[i]);
                }
            }
        }

        // 更新分组列表
        if (GroupedListRepeater.Visibility == Visibility.Visible)
        {
            UpdateGroupedListStatus();
        }
    }

    private void UpdateGroupedListStatus()
    {
        for (int i = 0; i < GroupedListRepeater.ItemsSourceView?.Count; i++)
        {
            var groupContainer = GroupedListRepeater.TryGetElement(i);
            if (groupContainer == null) continue;

            var innerRepeater = FindChildByType<ItemsRepeater>(groupContainer);
            if (innerRepeater == null) continue;

            for (int j = 0; j < innerRepeater.ItemsSourceView?.Count; j++)
            {
                var bossContainer = innerRepeater.TryGetElement(j);
                if (bossContainer is Border border && border.DataContext is Boss boss)
                {
                    UpdateBossItemUI(border, boss);
                }
            }
        }
    }

    private static T? FindChildByType<T>(DependencyObject parent) where T : DependencyObject
    {
        int childCount = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < childCount; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T result) return result;
            var found = FindChildByType<T>(child);
            if (found != null) return found;
        }
        return null;
    }

    private void LoadFilterComboBoxes()
    {
        FilterMapComboBox.Items.Clear();
        FilterMapComboBox.Items.Add(new ComboBoxItem { Content = "全部地图", Tag = "" });
        foreach (var map in ViewModel.Maps)
        {
            FilterMapComboBox.Items.Add(new ComboBoxItem { Content = map.Name, Tag = map.Id });
        }
        FilterMapComboBox.SelectedIndex = 0;
    }

    private void GroupedBossRepeater_Loaded(object sender, RoutedEventArgs e)
    {
        // ItemsRepeater 加载完成
    }

    private void GroupHeader_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (sender is not Border border || border.Tag is not BossGroup group || _compositor == null) return;

        var easing = _compositor.CreateCubicBezierEasingFunction(
            new Vector2(0.25f, 0.1f), new Vector2(0.25f, 1.0f));

        // 箭头旋转动画
        var chevron = FindChildByType<FontIcon>(border);
        if (chevron != null)
        {
            var chevronVisual = ElementCompositionPreview.GetElementVisual(chevron);
            chevronVisual.CenterPoint = new Vector3(
                (float)chevron.ActualWidth / 2, (float)chevron.ActualHeight / 2, 0f);

            var rotateAnim = _compositor.CreateScalarKeyFrameAnimation();
            rotateAnim.InsertKeyFrame(1f, group.IsExpanded ? -90f : 0f, easing);
            rotateAnim.Duration = TimeSpan.FromMilliseconds(250);
            chevronVisual.StartAnimation("RotationAngleInDegrees", rotateAnim);
        }

        if (group.IsExpanded)
        {
            // 收起：只用 opacity 淡出（不修改 Offset，避免干扰 ItemsRepeater 布局）
            var contentRepeater = FindSiblingItemsRepeater(border);
            if (contentRepeater != null && (contentRepeater.ItemsSourceView?.Count ?? 0) > 0)
            {
                var batch = _compositor.CreateScopedBatch(CompositionBatchTypes.Animation);

                int count = contentRepeater.ItemsSourceView!.Count;
                for (int i = 0; i < count; i++)
                {
                    var element = contentRepeater.TryGetElement(i);
                    if (element == null) continue;

                    var visual = ElementCompositionPreview.GetElementVisual(element);

                    var opacityAnim = _compositor.CreateScalarKeyFrameAnimation();
                    opacityAnim.InsertKeyFrame(1f, 0f, easing);
                    opacityAnim.Duration = TimeSpan.FromMilliseconds(180);

                    visual.StartAnimation("Opacity", opacityAnim);
                }

                batch.End();
                batch.Completed += (s, a) =>
                {
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        for (int i = 0; i < (contentRepeater.ItemsSourceView?.Count ?? 0); i++)
                        {
                            var element = contentRepeater.TryGetElement(i);
                            if (element == null) continue;
                            var visual = ElementCompositionPreview.GetElementVisual(element);
                            visual.StopAnimation("Opacity");
                            visual.Opacity = 1f;
                        }

                        foreach (var boss in group.Bosses)
                        {
                            if (_breathingVisuals.TryGetValue(boss.Id, out var bv))
                            {
                                bv.StopAnimation("Opacity");
                                bv.Opacity = 1f;
                                _breathingVisuals.Remove(boss.Id);
                            }
                            _breathingBossIds.Remove(boss.Id);
                            _lastBossStatus.Remove(boss.Id);
                        }

                        group.IsExpanded = false;
                    });
                };
            }
            else
            {
                group.IsExpanded = false;
            }
        }
        else
        {
            group.IsExpanded = true;
            var contentRepeater = FindSiblingItemsRepeater(border);
            if (contentRepeater != null)
            {
                contentRepeater.InvalidateMeasure();
                // 延迟到下一帧，等元素 realize 后再播放淡入动画
                DispatcherQueue.TryEnqueue(() =>
                {
                    int count = contentRepeater.ItemsSourceView?.Count ?? 0;
                    for (int i = 0; i < count; i++)
                    {
                        var element = contentRepeater.TryGetElement(i);
                        if (element == null) continue;

                        var visual = ElementCompositionPreview.GetElementVisual(element);
                        var opacityAnim = _compositor.CreateScalarKeyFrameAnimation();
                        opacityAnim.InsertKeyFrame(0f, 0f);
                        opacityAnim.InsertKeyFrame(1f, 1f, easing);
                        opacityAnim.Duration = TimeSpan.FromMilliseconds(200);
                        visual.StartAnimation("Opacity", opacityAnim);
                    }
                });
            }
        }
    }

    private static ItemsRepeater? FindSiblingItemsRepeater(Border header)
    {
        if (header.Parent is StackPanel parent)
        {
            foreach (var child in parent.Children)
            {
                if (child is ItemsRepeater repeater)
                    return repeater;
            }
        }
        return null;
    }

    private void GroupedBossItem_DataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        if (sender is Border border && args.NewValue is Boss boss)
        {
            if (!_animatedBossIds.Contains(boss.Id) || _isFirstLoad)
            {
                _animatedBossIds.Add(boss.Id);
                PlayEntranceAnimation(border);
            }
            UpdateBossItemUI(border, boss);
        }
        
        if (_isFirstLoad)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                _isFirstLoad = false;
                foreach (var group in ViewModel.GroupedBosses)
                    foreach (var b in group.Bosses)
                        _animatedBossIds.Add(b.Id);
            });
        }
    }

    private void PlayEntranceAnimation(FrameworkElement element)
    {
        if (_compositor == null) return;

        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.Opacity = 0;
        visual.Offset = new Vector3(0, 40, 0);

        var delay = TimeSpan.Zero;
        if (!_isFlatListFirstLoad)
        {
            delay = TimeSpan.FromMilliseconds(_entranceAnimationIndex * 50);
        }
        _entranceAnimationIndex++;

        var easing = _compositor.CreateCubicBezierEasingFunction(
            new Vector2(0.25f, 0.1f), new Vector2(0.25f, 1.0f));

        var opacityAnim = _compositor.CreateScalarKeyFrameAnimation();
        opacityAnim.InsertKeyFrame(0f, 0f);
        opacityAnim.InsertKeyFrame(1f, 1f, easing);
        opacityAnim.Duration = TimeSpan.FromMilliseconds(350);
        opacityAnim.DelayTime = delay;

        var offsetAnim = _compositor.CreateVector3KeyFrameAnimation();
        offsetAnim.InsertKeyFrame(0f, new Vector3(0, 40, 0));
        offsetAnim.InsertKeyFrame(1f, Vector3.Zero, easing);
        offsetAnim.Duration = TimeSpan.FromMilliseconds(400);
        offsetAnim.DelayTime = delay;

        visual.StartAnimation("Opacity", opacityAnim);
        visual.StartAnimation("Offset", offsetAnim);
    }

    private void UpdateBossItemUI(DependencyObject container, Boss boss)
    {
        if (container is not UIElement uiContainer) return;

        if (!_elementCache.TryGetValue(uiContainer, out var cached))
        {
            cached = (
                FindChildByName<Border>(container, "StatusBar"),
                FindChildByName<TextBlock>(container, "StatusText"),
                FindChildByName<TextBlock>(container, "SpawnTimeText"),
                FindChildByName<TextBlock>(container, "SpawnTimeCenterText"),
                FindChildByName<StackPanel>(container, "HoverActions"),
                FindChildByName<CheckBox>(container, "SelectCheckBox")
            );
            _elementCache[uiContainer] = cached;
        }

        var statusBar = cached.StatusBar;
        var statusText = cached.StatusText;
        var spawnTimeText = cached.SpawnTimeText;
        var spawnTimeCenterText = cached.SpawnTimeCenterText;
        var selectCheckBox = cached.SelectCheckBox;

        if (selectCheckBox != null)
        {
            selectCheckBox.Visibility = _isManageMode ? Visibility.Visible : Visibility.Collapsed;
            selectCheckBox.Tag = boss;
            selectCheckBox.IsChecked = _selectedBossIds.Contains(boss.Id);
        }

        var statusInfo = TimerService.GetBossStatus(boss);

        if (statusBar != null && statusText != null)
        {
            var currentStatus = statusInfo.Status;
            var previousStatus = _lastBossStatus.GetValueOrDefault(boss.Id, (BossStatus)(-1));
            var statusChanged = currentStatus != previousStatus;

            switch (currentStatus)
            {
                case BossStatus.Spawned:
                    if (statusChanged)
                    {
                        statusBar.Background = GetThemeBrush("StatusSpawnedBrush");
                        statusText.Foreground = GetThemeBrush("StatusSpawnedBrush");
                    }
                    if (statusText.Text != "已刷新")
                        statusText.Text = "已刷新";
                    if (spawnTimeCenterText != null)
                        spawnTimeCenterText.Text = "";
                    break;
                case BossStatus.Warning:
                    if (statusChanged)
                    {
                        statusBar.Background = GetThemeBrush("StatusWarningBrush");
                        statusText.Foreground = GetThemeBrush("StatusWarningBrush");
                    }
                    var warningText = FormatTimeSpan(statusInfo.RemainingTime);
                    if (statusText.Text != warningText)
                        statusText.Text = warningText;
                    if (spawnTimeCenterText != null)
                    {
                        var wTime = FormatSpawnTime(statusInfo.NextSpawnTime);
                        if (spawnTimeCenterText.Text != wTime)
                            spawnTimeCenterText.Text = wTime;
                    }
                    break;
                default:
                    if (statusChanged)
                    {
                        statusBar.Background = GetThemeBrush("StatusWaitingBrush");
                        statusText.Foreground = GetThemeBrush("TertiaryTextBrush");
                    }
                    var waitingText = FormatTimeSpan(statusInfo.RemainingTime);
                    if (statusText.Text != waitingText)
                        statusText.Text = waitingText;
                    if (spawnTimeCenterText != null)
                    {
                        var sTime = FormatSpawnTime(statusInfo.NextSpawnTime);
                        if (spawnTimeCenterText.Text != sTime)
                            spawnTimeCenterText.Text = sTime;
                    }
                    break;
            }

            if (statusChanged)
            {
                if (currentStatus == BossStatus.Spawned)
                    StartBreathingAnimation(boss.Id, statusBar);
                else
                    StopBreathingAnimation(boss.Id, statusBar);
                _lastBossStatus[boss.Id] = currentStatus;
            }
            else if (currentStatus == BossStatus.Spawned && !_breathingBossIds.Contains(boss.Id))
            {
                StartBreathingAnimation(boss.Id, statusBar);
            }
        }
    }

    private void StartBreathingAnimation(string bossId, FrameworkElement target)
    {
        if (_breathingBossIds.Contains(bossId) || _compositor == null) return;

        StopBreathingAnimation(bossId, target);

        var visual = ElementCompositionPreview.GetElementVisual(target);
        var easing = _compositor.CreateCubicBezierEasingFunction(
            new Vector2(0.42f, 0f), new Vector2(0.58f, 1f));

        var animation = _compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(0f, 1f);
        animation.InsertKeyFrame(0.5f, 0.6f, easing);
        animation.InsertKeyFrame(1f, 1f, easing);
        animation.Duration = TimeSpan.FromMilliseconds(2000);
        animation.IterationBehavior = AnimationIterationBehavior.Forever;

        visual.StartAnimation("Opacity", animation);
        _breathingVisuals[bossId] = visual;
        _breathingBossIds.Add(bossId);
    }

    private void StopBreathingAnimation(string bossId, FrameworkElement target)
    {
        if (_breathingVisuals.TryGetValue(bossId, out var visual))
        {
            visual.StopAnimation("Opacity");
            visual.Opacity = 1f;
            _breathingVisuals.Remove(bossId);
        }
        _breathingBossIds.Remove(bossId);
        target.Opacity = 1.0;
    }

    private static T? FindChildByName<T>(DependencyObject parent, string name) where T : FrameworkElement
    {
        int childCount = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < childCount; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T element && element.Name == name) return element;
            var result = FindChildByName<T>(child, name);
            if (result != null) return result;
        }
        return null;
    }

    private static string FormatTimeSpan(TimeSpan ts)
    {
        if (ts.TotalHours >= 1)
        {
            return $"{(int)ts.TotalHours}:{ts.Minutes:D2}:{ts.Seconds:D2}";
        }
        return $"{ts.Minutes:D2}:{ts.Seconds:D2}";
    }

    private static string FormatSpawnTime(DateTime? spawnTime)
    {
        if (spawnTime == null) return "";
        return spawnTime.Value.ToString("HH:mm") + " 刷新";
    }

    private void ViewMode_Click(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton radioButton && radioButton.Tag is string mode)
        {
            // 切换前记录位置
            RecordCurrentPositions();

            _animatedBossIds.Clear();
            _flatListAnimatedIds.Clear();
            _isFirstLoad = true;
            _isFlatListFirstLoad = true;
            _entranceAnimationIndex = 0;

            ViewModel.SetGroupModeCommand.Execute(mode);

            DispatcherQueue.TryEnqueue(() =>
            {
                _isFirstLoad = false;
                _isFlatListFirstLoad = false;
                foreach (var b in ViewModel.Bosses)
                    _flatListAnimatedIds.Add(b.Id);
                foreach (var group in ViewModel.GroupedBosses)
                    foreach (var b in group.Bosses)
                        _animatedBossIds.Add(b.Id);
            });
        }
    }

    private void SortModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SortModeComboBox.SelectedItem is ComboBoxItem item && item.Tag is string mode)
        {
            // 排序前记录位置
            RecordCurrentPositions();
            ViewModel.SetSortModeCommand.Execute(mode);
        }
    }

    private void FilterMapComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (FilterMapComboBox.SelectedItem is ComboBoxItem item)
        {
            RecordCurrentPositions();
            ViewModel.FilterMapId = item.Tag?.ToString();
        }
    }

    private async void AddBoss_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new AddEditBossDialog(ViewModel.Maps.ToList(), ViewModel.Levels.ToList())
        {
            XamlRoot = this.XamlRoot
        };

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary && dialog.Boss != null)
        {
            await ViewModel.AddBossCommand.ExecuteAsync(dialog.Boss);
        }
    }

    private async void EditBoss_Click(object sender, RoutedEventArgs e)
    {
        Boss? boss = null;
        if (sender is MenuFlyoutItem menuItem && menuItem.Tag is Boss b1) boss = b1;
        else if (sender is Button button && button.Tag is Boss b2) boss = b2;

        if (boss != null)
        {
            var dialog = new AddEditBossDialog(ViewModel.Maps.ToList(), ViewModel.Levels.ToList(), boss)
            {
                XamlRoot = this.XamlRoot
            };

            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                await ViewModel.UpdateBossCommand.ExecuteAsync(boss);
            }
        }
    }

    private async void KillBoss_Click(object sender, RoutedEventArgs e)
    {
        Boss? boss = null;
        if (sender is MenuFlyoutItem menuItem && menuItem.Tag is Boss b1) boss = b1;
        else if (sender is Button button && button.Tag is Boss b2) boss = b2;

        if (boss != null)
        {
            // 记录位置用于动画
            RecordCurrentPositions();

            await App.TimerService.KillBossAsync(boss);
            await ViewModel.RefreshBossesAsync();
        }
    }

    private async void DeleteBoss_Click(object sender, RoutedEventArgs e)
    {
        Boss? boss = null;
        if (sender is MenuFlyoutItem menuItem && menuItem.Tag is Boss b1) boss = b1;
        else if (sender is Button button && button.Tag is Boss b2) boss = b2;

        if (boss != null)
        {
            var confirmDialog = new ContentDialog
            {
                Title = "确认删除",
                Content = $"确定要删除 {boss.Name} 吗？",
                PrimaryButtonText = "删除",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = this.XamlRoot,
                RequestedTheme = App.CurrentTheme
            };

            var result = await confirmDialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                await ViewModel.DeleteBossCommand.ExecuteAsync(boss);
            }
        }
    }

    private async void MapManager_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new MapManagerDialog(ViewModel.Maps.ToList())
        {
            XamlRoot = this.XamlRoot
        };

        await dialog.ShowAsync();

        await ViewModel.InitializeAsync();
        LoadFilterComboBoxes();
    }


    private void BossCard_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Border border)
        {
            border.Background = GetThemeBrush("CardHoverBrush");

            StackPanel? hoverActions = null;
            if (_elementCache.TryGetValue(border, out var cached))
                hoverActions = cached.HoverActions;
            else
                hoverActions = FindChildByName<StackPanel>(border, "HoverActions");

            if (hoverActions != null && _compositor != null)
            {
                var visual = ElementCompositionPreview.GetElementVisual(hoverActions);
                var animation = _compositor.CreateScalarKeyFrameAnimation();
                animation.InsertKeyFrame(1f, 1f);
                animation.Duration = TimeSpan.FromMilliseconds(150);
                visual.StartAnimation("Opacity", animation);
            }
        }
    }

    private void BossCard_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Border border)
        {
            border.Background = GetThemeBrush("CardBackgroundBrush");

            StackPanel? hoverActions = null;
            if (_elementCache.TryGetValue(border, out var cached))
                hoverActions = cached.HoverActions;
            else
                hoverActions = FindChildByName<StackPanel>(border, "HoverActions");

            if (hoverActions != null && _compositor != null)
            {
                var visual = ElementCompositionPreview.GetElementVisual(hoverActions);
                var animation = _compositor.CreateScalarKeyFrameAnimation();
                animation.InsertKeyFrame(1f, 0f);
                animation.Duration = TimeSpan.FromMilliseconds(150);
                visual.StartAnimation("Opacity", animation);
            }
        }
    }

    private void BossCard_RightTapped(object sender, RightTappedRoutedEventArgs e) { }

    private void BossMenuFlyout_Opening(object sender, object e)
    {
        if (sender is MenuFlyout flyout)
        {
            Boss? targetBoss = null;
            foreach (var item in flyout.Items.OfType<MenuFlyoutItem>())
            {
                if (item.Tag is Boss b) { targetBoss = b; break; }
            }

            if (targetBoss != null)
            {
                foreach (var item in flyout.Items.OfType<MenuFlyoutItem>())
                {
                    if (item.Tag is Boss && string.IsNullOrEmpty(item.Text))
                    {
                        item.Text = targetBoss.IsEnabled ? "禁用" : "启用";
                    }
                }
            }
        }
    }

    private async void ToggleBossEnabled_Click(object sender, RoutedEventArgs e)
    {
        Boss? boss = null;
        if (sender is MenuFlyoutItem item) boss = item.Tag as Boss;
        else if (sender is Button btn) boss = btn.Tag as Boss;
        if (boss != null)
        {
            RecordCurrentPositions();
            await ViewModel.ToggleBossEnabledCommand.ExecuteAsync(boss);
        }
    }

    // ── 管理模式 ──

    private void ManageMode_Click(object sender, RoutedEventArgs e)
    {
        _isManageMode = !_isManageMode;
        _selectedBossIds.Clear();

        BatchActionBar.Visibility = _isManageMode ? Visibility.Visible : Visibility.Collapsed;
        ManageModeIcon.Glyph = _isManageMode ? "" : "";
        UpdateSelectedCount();

        _elementCache.Clear();
        RefreshAllBossStatus();
    }

    private void BossCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox checkBox && checkBox.Tag is Boss boss)
        {
            if (checkBox.IsChecked == true)
                _selectedBossIds.Add(boss.Id);
            else
                _selectedBossIds.Remove(boss.Id);
            UpdateSelectedCount();
        }
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        var selectAll = SelectAllCheckBox.IsChecked == true;
        _selectedBossIds.Clear();

        if (selectAll)
        {
            foreach (var boss in ViewModel.Bosses)
                _selectedBossIds.Add(boss.Id);
        }

        _elementCache.Clear();
        RefreshAllBossStatus();
        UpdateSelectedCount();
    }

    private void InvertSelection_Click(object sender, RoutedEventArgs e)
    {
        var allIds = ViewModel.Bosses.Select(b => b.Id).ToHashSet();
        var newSelected = allIds.Except(_selectedBossIds).ToHashSet();
        _selectedBossIds.Clear();
        foreach (var id in newSelected)
            _selectedBossIds.Add(id);

        SelectAllCheckBox.IsChecked = _selectedBossIds.Count == ViewModel.Bosses.Count;
        _elementCache.Clear();
        RefreshAllBossStatus();
        UpdateSelectedCount();
    }

    private void UpdateSelectedCount()
    {
        var count = _selectedBossIds.Count;
        SelectedCountText.Text = count > 0 ? $"已选择 {count} 个" : "";
        BatchDeleteText.Text = count > 0 ? $"删除选中({count})" : "删除选中";
        BatchKillText.Text = count > 0 ? $"批量击杀({count})" : "批量击杀";
        BatchResetText.Text = count > 0 ? $"批量重置({count})" : "批量重置";
    }

    private async void BatchKill_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedBossIds.Count == 0) return;

        RecordCurrentPositions();
        var toKill = ViewModel.Bosses.Where(b => _selectedBossIds.Contains(b.Id)).ToList();
        var now = DateTime.Now;
        foreach (var boss in toKill)
        {
            boss.LastKillTime = now;
        }
        await App.DataService.SaveBossesAsync(ViewModel.AllBosses);
        await ViewModel.RefreshBossesAsync();

        _selectedBossIds.Clear();
        UpdateSelectedCount();
        _elementCache.Clear();
        RefreshAllBossStatus();
    }

    private async void BatchReset_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedBossIds.Count == 0) return;

        var confirmDialog = new ContentDialog
        {
            Title = "确认批量重置",
            Content = $"确定要重置选中的 {_selectedBossIds.Count} 个 Boss 的击杀记录吗？",
            PrimaryButtonText = "重置",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = this.XamlRoot,
            RequestedTheme = App.CurrentTheme
        };

        var result = await confirmDialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            RecordCurrentPositions();
            var toReset = ViewModel.Bosses.Where(b => _selectedBossIds.Contains(b.Id)).ToList();
            foreach (var boss in toReset)
            {
                boss.LastKillTime = null;
            }
            await App.DataService.SaveBossesAsync(ViewModel.AllBosses);
            await ViewModel.RefreshBossesAsync();

            _selectedBossIds.Clear();
            UpdateSelectedCount();
            _elementCache.Clear();
            RefreshAllBossStatus();
        }
    }

    private async void BatchDelete_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedBossIds.Count == 0) return;

        var confirmDialog = new ContentDialog
        {
            Title = "确认批量删除",
            Content = $"确定要删除选中的 {_selectedBossIds.Count} 个 Boss 吗？",
            PrimaryButtonText = "删除",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = this.XamlRoot,
            RequestedTheme = App.CurrentTheme
        };

        var result = await confirmDialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            var toDelete = ViewModel.Bosses.Where(b => _selectedBossIds.Contains(b.Id)).ToList();
            foreach (var boss in toDelete)
            {
                await ViewModel.DeleteBossCommand.ExecuteAsync(boss);
            }

            _selectedBossIds.Clear();
            UpdateSelectedCount();
        }
    }

    private void UpdateRoomStatusBar()
    {
        var vm = App.RoomViewModel;
        if (vm.IsInRoom)
        {
            LocalModePanel.Visibility = Visibility.Collapsed;
            RoomModePanel.Visibility = Visibility.Visible;
            RoomStatusName.Text = vm.RoomName;
            RoomStatusCode.Text = vm.RoomCode;
            var online = vm.Members.Count(m => m.IsOnline);
            RoomStatusMembers.Text = $"{online}/{vm.Members.Count} 在线";
            RoomStatusButtonText.Text = "断开";
        }
        else
        {
            LocalModePanel.Visibility = Visibility.Visible;
            RoomModePanel.Visibility = Visibility.Collapsed;
            RoomStatusButtonText.Text = "连接房间";
        }
    }

    private async void RoomStatus_Click(object sender, RoutedEventArgs e)
    {
        var vm = App.RoomViewModel;
        if (vm.IsInRoom)
        {
            await vm.LeaveRoomCommand.ExecuteAsync(null);
        }
        else
        {
            if (!App.AuthService.IsLoggedIn)
            {
                var tip = new ContentDialog
                {
                    Title = "提示",
                    Content = "请先登录账号",
                    CloseButtonText = "确定",
                    XamlRoot = this.XamlRoot,
                    RequestedTheme = App.CurrentTheme,
                };
                await tip.ShowAsync();
                return;
            }

            var dialog = new ContentDialog
            {
                Title = "连接房间",
                PrimaryButtonText = "创建房间",
                SecondaryButtonText = "加入房间",
                CloseButtonText = "取消",
                XamlRoot = this.XamlRoot,
                RequestedTheme = App.CurrentTheme,
            };

            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                var createDialog = new ContentDialog
                {
                    Title = "创建房间",
                    PrimaryButtonText = "创建",
                    CloseButtonText = "取消",
                    XamlRoot = this.XamlRoot,
                    RequestedTheme = App.CurrentTheme,
                };
                var panel = new StackPanel { Spacing = 12, MinWidth = 300 };
                var nameBox = new TextBox { Header = "房间名称", PlaceholderText = "输入房间名称" };
                var passwordBox = new PasswordBox { Header = "密码 (可选)", PlaceholderText = "留空则无密码" };
                panel.Children.Add(nameBox);
                panel.Children.Add(passwordBox);
                createDialog.Content = panel;

                var createResult = await createDialog.ShowAsync();
                if (createResult == ContentDialogResult.Primary)
                {
                    var name = nameBox.Text.Trim();
                    if (string.IsNullOrEmpty(name)) name = $"{App.AuthService.CurrentUser?.Username}的房间";
                    var password = string.IsNullOrEmpty(passwordBox.Password) ? null : passwordBox.Password;
                    await vm.CreateRoomCommand.ExecuteAsync((name, password));
                }
            }
            else if (result == ContentDialogResult.Secondary)
            {
                var joinDialog = new ContentDialog
                {
                    Title = "加入房间",
                    PrimaryButtonText = "加入",
                    CloseButtonText = "取消",
                    XamlRoot = this.XamlRoot,
                    RequestedTheme = App.CurrentTheme,
                };
                var panel = new StackPanel { Spacing = 12, MinWidth = 300 };
                var codeBox = new TextBox { Header = "房间码", PlaceholderText = "输入6位房间码", MaxLength = 6 };
                var passwordBox = new PasswordBox { Header = "密码 (如需)", PlaceholderText = "无密码则留空" };
                panel.Children.Add(codeBox);
                panel.Children.Add(passwordBox);
                joinDialog.Content = panel;

                var joinResult = await joinDialog.ShowAsync();
                if (joinResult == ContentDialogResult.Primary)
                {
                    var code = codeBox.Text.Trim().ToUpper();
                    if (string.IsNullOrEmpty(code)) return;
                    var password = string.IsNullOrEmpty(passwordBox.Password) ? null : passwordBox.Password;
                    await vm.JoinRoomCommand.ExecuteAsync((code, password));
                }
            }
        }
    }
}
