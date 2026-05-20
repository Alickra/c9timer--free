using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using C9Timer.Models;
using C9Timer.Services;

namespace C9Timer.ViewModels;

public partial class SettingsViewModel : ViewModelBase
{
    private readonly IDataService _dataService;

    [ObservableProperty]
    private AppSettings _settings = new();

    [ObservableProperty]
    private ObservableCollection<BossLevel> _levels = new();

    [ObservableProperty]
    private ObservableCollection<Map> _maps = new();

    private bool _settingsLoaded;

    public SettingsViewModel(IDataService dataService)
    {
        _dataService = dataService;
    }

    public async Task InitializeAsync()
    {
        IsLoading = true;
        try
        {
            // Settings 只在首次加载，后续进入设置页不覆盖内存中的值
            if (!_settingsLoaded)
            {
                Settings = await _dataService.LoadSettingsAsync();
                _settingsLoaded = true;
            }
            
            var levels = await _dataService.LoadLevelsAsync();
            var maps = await _dataService.LoadMapsAsync();

            Levels = new ObservableCollection<BossLevel>(levels.OrderBy(l => l.SortOrder));
            Maps = new ObservableCollection<Map>(maps.OrderBy(m => m.SortOrder));
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        await _dataService.SaveSettingsAsync(Settings);
    }

    [RelayCommand]
    private async Task AddLevelAsync(BossLevel level)
    {
        level.Id = Guid.NewGuid().ToString();
        level.SortOrder = Levels.Count + 1;
        Levels.Add(level);
        await _dataService.SaveLevelsAsync(Levels.ToList());
    }

    [RelayCommand]
    private async Task UpdateLevelAsync(BossLevel level)
    {
        await _dataService.SaveLevelsAsync(Levels.ToList());
    }

    [RelayCommand]
    private async Task DeleteLevelAsync(BossLevel level)
    {
        Levels.Remove(level);
        await _dataService.SaveLevelsAsync(Levels.ToList());
    }

    [RelayCommand]
    private async Task ResetLevelsAsync()
    {
        await _dataService.ResetLevelsToDefaultAsync();
        var levels = await _dataService.LoadLevelsAsync();
        Levels = new ObservableCollection<BossLevel>(levels.OrderBy(l => l.SortOrder));
    }

    [RelayCommand]
    private async Task AddMapAsync(Map map)
    {
        map.Id = Guid.NewGuid().ToString();
        map.SortOrder = Maps.Count + 1;
        Maps.Add(map);
        await _dataService.SaveMapsAsync(Maps.ToList());
    }

    [RelayCommand]
    private async Task UpdateMapAsync(Map map)
    {
        await _dataService.SaveMapsAsync(Maps.ToList());
    }

    [RelayCommand]
    private async Task DeleteMapAsync(Map map)
    {
        Maps.Remove(map);
        await _dataService.SaveMapsAsync(Maps.ToList());
    }

    [RelayCommand]
    private async Task ResetMapsAsync()
    {
        await _dataService.ResetMapsToDefaultAsync();
        var maps = await _dataService.LoadMapsAsync();
        Maps = new ObservableCollection<Map>(maps.OrderBy(m => m.SortOrder));
    }

    [RelayCommand]
    private async Task UpdateLevelOrderAsync()
    {
        for (int i = 0; i < Levels.Count; i++)
        {
            Levels[i].SortOrder = i + 1;
        }
        await _dataService.SaveLevelsAsync(Levels.ToList());
    }

    [RelayCommand]
    private async Task UpdateMapOrderAsync()
    {
        for (int i = 0; i < Maps.Count; i++)
        {
            Maps[i].SortOrder = i + 1;
        }
        await _dataService.SaveMapsAsync(Maps.ToList());
    }
}
