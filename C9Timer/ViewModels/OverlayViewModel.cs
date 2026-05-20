using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using C9Timer.Models;
using C9Timer.Services;
using System.Collections.ObjectModel;

namespace C9Timer.ViewModels;

/// <summary>
/// 悬浮窗 ViewModel
/// </summary>
public partial class OverlayViewModel : ObservableObject, IDisposable
{
    private readonly IDataService _dataService;
    private readonly ITimerService _timerService;
    private bool _disposed;

    [ObservableProperty]
    private ObservableCollection<BossStatusInfo> _bossStatusList = new();

    [ObservableProperty]
    private BossStatusInfo? _selectedBoss;

    [ObservableProperty]
    private int _selectedIndex = 0;

    private List<Boss> _cachedBosses = new();

    public OverlayViewModel(IDataService dataService, ITimerService timerService)
    {
        _dataService = dataService;
        _timerService = timerService;

        // 订阅定时器事件
        _timerService.Tick += OnTimerTick;
    }

    /// <summary>
    /// 异步初始化，确保数据加载完成后再使用
    /// </summary>
    public async Task InitializeAsync()
    {
        await LoadDataAsync();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _timerService.Tick -= OnTimerTick;
        _disposed = true;
    }

    private async Task LoadDataAsync()
    {
        _cachedBosses = await _dataService.LoadBossesAsync();
        var enabledBosses = _cachedBosses.Where(b => b.IsEnabled).ToList();
        
        UpdateBossStatus(enabledBosses);
        
        // 默认选中第一个
        if (BossStatusList.Count > 0)
        {
            SelectedBoss = BossStatusList[0];
            SelectedIndex = 0;
        }
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        // 在 UI 线程更新
        App.GetMainWindow()?.DispatcherQueue.TryEnqueue(() =>
        {
            RefreshBossStatus();
        });
    }

    private void RefreshBossStatus()
    {
        // 使用缓存的 boss 列表，避免每秒从文件读取
        var enabledBosses = _cachedBosses.Where(b => b.IsEnabled).ToList();
        UpdateBossStatus(enabledBosses);
    }

    /// <summary>
    /// 重新从文件加载 boss 数据并刷新（在外部数据变更时调用）
    /// </summary>
    public async Task ReloadBossesAsync()
    {
        _cachedBosses = await _dataService.LoadBossesAsync();
        RefreshBossStatus();
    }

    private void UpdateBossStatus(List<Boss> bosses)
    {
        var statusList = _timerService.GetAllBossStatus(bosses);
        
        BossStatusList.Clear();
        foreach (var status in statusList)
        {
            BossStatusList.Add(status);
        }
    }

    /// <summary>
    /// 选择上一个 Boss
    /// </summary>
    [RelayCommand]
    public void SelectPreviousBoss()
    {
        if (BossStatusList.Count == 0) return;

        SelectedIndex--;
        if (SelectedIndex < 0)
            SelectedIndex = BossStatusList.Count - 1;

        SelectedBoss = BossStatusList[SelectedIndex];
    }

    /// <summary>
    /// 选择下一个 Boss
    /// </summary>
    [RelayCommand]
    public void SelectNextBoss()
    {
        if (BossStatusList.Count == 0) return;

        SelectedIndex++;
        if (SelectedIndex >= BossStatusList.Count)
            SelectedIndex = 0;

        SelectedBoss = BossStatusList[SelectedIndex];
    }

    /// <summary>
    /// 击杀选中的 Boss
    /// </summary>
    [RelayCommand]
    public async Task KillSelectedBossAsync()
    {
        if (SelectedBoss == null) return;

        await _timerService.KillBossAsync(SelectedBoss.Boss);
        
        // 刷新状态
        RefreshBossStatus();
    }
}
