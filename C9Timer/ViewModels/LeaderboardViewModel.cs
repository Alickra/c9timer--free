using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using C9Timer.Models;
using C9Timer.Services;

namespace C9Timer.ViewModels;

public partial class LeaderboardViewModel : ViewModelBase
{
    private readonly LeaderboardService _leaderboardService;

    [ObservableProperty]
    private ObservableCollection<LeaderboardEntry> _entries = new();

    [ObservableProperty]
    private string _period = "alltime";

    [ObservableProperty]
    private string _scope = "global";

    [ObservableProperty]
    private string _region = string.Empty;

    [ObservableProperty]
    private int? _myRank;

    [ObservableProperty]
    private int _myKillCount;

    public LeaderboardViewModel(LeaderboardService leaderboardService)
    {
        _leaderboardService = leaderboardService;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            List<LeaderboardEntry> entries;
            if (Scope == "global" || string.IsNullOrEmpty(Region))
            {
                entries = await _leaderboardService.GetGlobalLeaderboardAsync(Period);
            }
            else
            {
                entries = await _leaderboardService.GetServerLeaderboardAsync(Region, Period);
            }
            Entries = new ObservableCollection<LeaderboardEntry>(entries);

            var myRank = await _leaderboardService.GetMyRankAsync(Period);
            if (myRank != null)
            {
                MyRank = myRank.Rank;
                MyKillCount = myRank.KillCount;
            }
            else
            {
                MyRank = null;
                MyKillCount = 0;
            }
        }
        catch { }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task SetPeriodAsync(string period)
    {
        Period = period;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task SetScopeAsync(string scope)
    {
        Scope = scope;
        await LoadAsync();
    }
}
