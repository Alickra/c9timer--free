using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using C9Timer.Models;
using C9Timer.Services;

namespace C9Timer.ViewModels;

public partial class BossListViewModel : ViewModelBase
{
    private readonly IDataService _dataService;
    private List<Boss> _allBosses = new();
    public List<Boss> AllBosses => _allBosses;
    private bool _isUpdating;
    
    public event EventHandler? BeforeReorder;

    [ObservableProperty]
    private ObservableCollection<Boss> _bosses = new();

    [ObservableProperty]
    private ObservableCollection<Map> _maps = new();

    [ObservableProperty]
    private ObservableCollection<BossLevel> _levels = new();

    [ObservableProperty]
    private ObservableCollection<BossGroup> _groupedBosses = new();

    [ObservableProperty]
    private string _groupMode = "flat";

    [ObservableProperty]
    private string _sortMode = "smart";

    private string? _filterMapId;
    public string? FilterMapId
    {
        get => _filterMapId;
        set
        {
            if (SetProperty(ref _filterMapId, value))
            {
                ApplyFilterAndGroup();
            }
        }
    }

    private string? _filterLevelId;
    public string? FilterLevelId
    {
        get => _filterLevelId;
        set
        {
            if (SetProperty(ref _filterLevelId, value))
            {
                ApplyFilterAndGroup();
            }
        }
    }

    public bool IsEmpty => !IsLoading && Bosses.Count == 0;
    public bool IsGrouped => GroupMode != "flat";

    public new bool IsLoading
    {
        get => base.IsLoading;
        set
        {
            if (base.IsLoading != value)
            {
                base.IsLoading = value;
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
    }

    public BossListViewModel(IDataService dataService)
    {
        _dataService = dataService;
    }

    public async Task InitializeAsync()
    {
        IsLoading = true;
        try
        {
            var levels = await _dataService.LoadLevelsAsync();
            var maps = await _dataService.LoadMapsAsync();
            var bosses = await _dataService.LoadBossesAsync();

            Levels = new ObservableCollection<BossLevel>(levels.OrderBy(l => l.SortOrder));
            Maps = new ObservableCollection<Map>(maps.OrderBy(m => m.SortOrder));
            
            // 取消订阅旧的 Boss 事件
            UnsubscribeBossEvents();
            
            _allBosses = bosses;
            
            // 订阅新的 Boss 事件
            SubscribeBossEvents();

            ApplyFilterAndGroup();
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void SubscribeBossEvents()
    {
        foreach (var boss in _allBosses)
        {
            boss.PropertyChanged += Boss_PropertyChanged;
        }
    }

    private void UnsubscribeBossEvents()
    {
        foreach (var boss in _allBosses)
        {
            boss.PropertyChanged -= Boss_PropertyChanged;
        }
    }

    private async void Boss_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isUpdating) return;

        // 当 IsEnabled 变化时，重新排序并保存
        if (e.PropertyName == nameof(Boss.IsEnabled))
        {
            _isUpdating = true;
            try
            {
                await _dataService.SaveBossesAsync(_allBosses);
                ApplyFilterAndGroup();
            }
            finally
            {
                _isUpdating = false;
            }
        }
    }

    public async Task RefreshLevelsAsync()
    {
        var levels = await _dataService.LoadLevelsAsync();
        Levels = new ObservableCollection<BossLevel>(levels.OrderBy(l => l.SortOrder));
        ApplyFilterAndGroup();
    }

    public async Task RefreshMapsAsync()
    {
        var maps = await _dataService.LoadMapsAsync();
        Maps = new ObservableCollection<Map>(maps.OrderBy(m => m.SortOrder));
        ApplyFilterAndGroup();
    }

    public async Task RefreshBossesAsync()
    {
        // 取消订阅旧的 Boss 事件
        UnsubscribeBossEvents();
        
        var bosses = await _dataService.LoadBossesAsync();
        _allBosses = bosses;
        
        // 订阅新的 Boss 事件
        SubscribeBossEvents();
        
        ApplyFilterAndGroup();
    }

    [RelayCommand]
    private async Task AddBossAsync(Boss boss)
    {
        boss.Id = Guid.NewGuid().ToString();
        boss.SortOrder = _allBosses.Count + 1;
        
        // 订阅新 Boss 的事件
        boss.PropertyChanged += Boss_PropertyChanged;
        
        _allBosses.Add(boss);
        await _dataService.SaveBossesAsync(_allBosses);
        ApplyFilterAndGroup();
    }

    [RelayCommand]
    private async Task UpdateBossAsync(Boss boss)
    {
        await _dataService.SaveBossesAsync(_allBosses);
        ApplyFilterAndGroup();
    }

    [RelayCommand]
    private async Task DeleteBossAsync(Boss boss)
    {
        // 取消订阅事件
        boss.PropertyChanged -= Boss_PropertyChanged;
        
        _allBosses.Remove(boss);
        await _dataService.SaveBossesAsync(_allBosses);
        ApplyFilterAndGroup();
    }

    [RelayCommand]
    private async Task ToggleBossEnabledAsync(Boss boss)
    {
        boss.IsEnabled = !boss.IsEnabled;
        await _dataService.SaveBossesAsync(_allBosses);
        ApplyFilterAndGroup();
    }

    [RelayCommand]
    private async Task KillBossAsync(Boss boss)
    {
        boss.LastKillTime = DateTime.Now;
        await _dataService.SaveBossesAsync(_allBosses);
        ApplyFilterAndGroup();

        if (App.RoomViewModel.IsInRoom)
        {
            _ = App.RoomViewModel.NotifyBossKillAsync(boss.Id, boss.LastKillTime.Value);
        }
    }

    [RelayCommand]
    private void SetGroupMode(string mode)
    {
        GroupMode = mode;
        OnPropertyChanged(nameof(IsGrouped));
        ApplyFilterAndGroup();
    }

    [RelayCommand]
    private void SetSortMode(string mode)
    {
        SortMode = mode;
        ApplyFilterAndGroup();
    }

    private void ApplyFilterAndGroup()
    {
        BeforeReorder?.Invoke(this, EventArgs.Empty);

        // 1. 筛选
        var filtered = _allBosses.AsEnumerable();

        if (!string.IsNullOrEmpty(FilterMapId))
        {
            filtered = filtered.Where(b => b.MapId == FilterMapId);
        }

        if (!string.IsNullOrEmpty(FilterLevelId))
        {
            filtered = filtered.Where(b => b.LevelId == FilterLevelId);
        }

        // 2. 排序
        var sorted = ApplySorting(filtered).ToList();

        // 3. 更新平铺列表（使用智能更新以支持动画）
        UpdateBossesCollection(sorted);

        // 4. 分组
        ApplyGrouping(sorted);

        OnPropertyChanged(nameof(IsEmpty));
    }

    private void UpdateBossesCollection(List<Boss> sorted)
    {
        var sortedIds = new HashSet<string>(sorted.Select(b => b.Id));

        for (int i = Bosses.Count - 1; i >= 0; i--)
        {
            if (!sortedIds.Contains(Bosses[i].Id))
            {
                Bosses.RemoveAt(i);
            }
        }

        for (int i = 0; i < sorted.Count; i++)
        {
            var boss = sorted[i];
            var currentIndex = FindIndexById(Bosses, boss.Id);

            if (currentIndex == -1)
            {
                Bosses.Insert(i, boss);
            }
            else
            {
                if (!ReferenceEquals(Bosses[currentIndex], boss))
                    Bosses[currentIndex] = boss;
                if (currentIndex != i)
                    Bosses.Move(currentIndex, i);
            }
        }
    }

    private static int FindIndexById(ObservableCollection<Boss> collection, string id)
    {
        for (int i = 0; i < collection.Count; i++)
        {
            if (collection[i].Id == id)
                return i;
        }
        return -1;
    }

    private IEnumerable<Boss> ApplySorting(IEnumerable<Boss> bosses)
    {
        if (SortMode == "smart")
        {
            return bosses
                .OrderByDescending(b => b.IsEnabled)
                .ThenBy(b => GetRemainingTime(b))
                .ThenByDescending(b => GetBossPriority(b));
        }
        else
        {
            return bosses
                .OrderByDescending(b => b.IsEnabled)
                .ThenBy(b => b.SortOrder);
        }
    }

    private void ApplyGrouping(List<Boss> bosses)
    {
        GroupedBosses.Clear();

        if (GroupMode == "flat")
        {
            return;
        }

        var groups = GroupMode switch
        {
            "map" => bosses.GroupBy(b => b.MapId)
                .Select(g => new BossGroup
                {
                    Key = g.Key,
                    Name = Maps.FirstOrDefault(m => m.Id == g.Key)?.Name ?? "未知地图",
                    Bosses = new ObservableCollection<Boss>(g)
                }),
            "level" => bosses.GroupBy(b => b.LevelId)
                .Select(g => new BossGroup
                {
                    Key = g.Key,
                    Name = Levels.FirstOrDefault(l => l.Id == g.Key)?.Name ?? "未知等级",
                    Color = Levels.FirstOrDefault(l => l.Id == g.Key)?.Color ?? "#808080",
                    Bosses = new ObservableCollection<Boss>(g)
                })
                .OrderByDescending(g => Levels.FirstOrDefault(l => l.Id == g.Key)?.Priority ?? 0),
            "status" => bosses.GroupBy(b => GetBossStatusKey(b))
                .Select(g => new BossGroup
                {
                    Key = g.Key,
                    Name = g.Key switch
                    {
                        "spawned" => "已刷新",
                        "warning" => "即将刷新",
                        _ => "等待中"
                    },
                    Color = g.Key switch
                    {
                        "spawned" => "#4CAF50",
                        "warning" => "#FFC107",
                        _ => "#9E9E9E"
                    },
                    Bosses = new ObservableCollection<Boss>(g)
                })
                .OrderBy(g => g.Key switch { "spawned" => 0, "warning" => 1, _ => 2 }),
            _ => Enumerable.Empty<BossGroup>()
        };

        foreach (var group in groups)
        {
            GroupedBosses.Add(group);
        }
    }

    private string GetBossStatusKey(Boss boss)
    {
        if (boss.LastKillTime == null) return "spawned";

        var nextSpawn = boss.LastKillTime.Value.AddMinutes(boss.RefreshInterval);
        var remaining = nextSpawn - DateTime.Now;

        if (remaining <= TimeSpan.Zero) return "spawned";
        if (remaining.TotalMinutes <= 5) return "warning";
        return "waiting";
    }

    private TimeSpan GetRemainingTime(Boss boss)
    {
        if (boss.LastKillTime == null) return TimeSpan.Zero;
        var nextSpawn = boss.LastKillTime.Value.AddMinutes(boss.RefreshInterval);
        return nextSpawn - DateTime.Now;
    }

    private int GetBossPriority(Boss boss)
    {
        var level = Levels.FirstOrDefault(l => l.Id == boss.LevelId);
        return level?.Priority ?? 0;
    }
}

// 分组模型
public partial class BossGroup : ObservableObject
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Color { get; set; } = "#808080";
    public ObservableCollection<Boss> Bosses { get; set; } = new();

    [ObservableProperty]
    private bool _isExpanded = true;
}
