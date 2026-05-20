using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using C9Timer.Models;
using C9Timer.Services;

namespace C9Timer.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly IDataService _dataService;

    [ObservableProperty]
    private string _currentMapName = string.Empty;

    [ObservableProperty]
    private int _selectedBossIndex = -1;

    [ObservableProperty]
    private List<Boss> _bosses = new();

    [ObservableProperty]
    private List<Map> _maps = new();

    [ObservableProperty]
    private List<BossLevel> _levels = new();

    [ObservableProperty]
    private AppSettings _settings = new();

    [ObservableProperty]
    private Map? _currentMap;

    public MainViewModel(IDataService dataService)
    {
        _dataService = dataService;
    }

    public async Task InitializeAsync()
    {
        IsLoading = true;
        try
        {
            Levels = await _dataService.LoadLevelsAsync();
            Maps = await _dataService.LoadMapsAsync();
            Bosses = await _dataService.LoadBossesAsync();
            Settings = await _dataService.LoadSettingsAsync();

            if (Maps.Count > 0)
            {
                CurrentMap = Maps[0];
                CurrentMapName = CurrentMap.Name;
            }
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void SelectNextBoss()
    {
        var enabledBosses = Bosses.Where(b => b.IsEnabled).ToList();
        if (enabledBosses.Count == 0) return;

        SelectedBossIndex = (SelectedBossIndex + 1) % enabledBosses.Count;
    }

    [RelayCommand]
    private void SelectPreviousBoss()
    {
        var enabledBosses = Bosses.Where(b => b.IsEnabled).ToList();
        if (enabledBosses.Count == 0) return;

        SelectedBossIndex = SelectedBossIndex <= 0 
            ? enabledBosses.Count - 1 
            : SelectedBossIndex - 1;
    }

    [RelayCommand]
    private async Task KillSelectedBossAsync()
    {
        var enabledBosses = Bosses.Where(b => b.IsEnabled).ToList();
        if (SelectedBossIndex < 0 || SelectedBossIndex >= enabledBosses.Count) return;

        var boss = enabledBosses[SelectedBossIndex];
        await App.TimerService.KillBossAsync(boss);
    }

    [RelayCommand]
    private void SelectNextMap()
    {
        if (Maps.Count == 0) return;

        var currentIndex = CurrentMap != null ? Maps.IndexOf(CurrentMap) : -1;
        var nextIndex = (currentIndex + 1) % Maps.Count;
        CurrentMap = Maps[nextIndex];
        CurrentMapName = CurrentMap.Name;
    }

    [RelayCommand]
    private void SelectPreviousMap()
    {
        if (Maps.Count == 0) return;

        var currentIndex = CurrentMap != null ? Maps.IndexOf(CurrentMap) : 0;
        var prevIndex = currentIndex <= 0 ? Maps.Count - 1 : currentIndex - 1;
        CurrentMap = Maps[prevIndex];
        CurrentMapName = CurrentMap.Name;
    }

    public void SelectMapById(string mapId)
    {
        var map = Maps.FirstOrDefault(m => m.Id == mapId);
        if (map != null)
        {
            CurrentMap = map;
            CurrentMapName = map.Name;
        }
    }
}
