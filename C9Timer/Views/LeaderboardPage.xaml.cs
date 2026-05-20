using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using C9Timer.Models;

namespace C9Timer.Views;

public sealed partial class LeaderboardPage : Page
{
    public LeaderboardPage()
    {
        this.InitializeComponent();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        if (!App.AuthService.IsLoggedIn)
        {
            NotLoggedInPanel.Visibility = Visibility.Visible;
            return;
        }
        NotLoggedInPanel.Visibility = Visibility.Collapsed;

        try
        {
            var regions = await App.ForumService.GetRegionsAsync();
            RegionComboBox.Items.Clear();
            foreach (var r in regions.Where(r => r.Id != "all"))
            {
                RegionComboBox.Items.Add(new ComboBoxItem { Content = r.Name, Tag = r.Name });
            }
            if (RegionComboBox.Items.Count > 0)
                RegionComboBox.SelectedIndex = 0;
        }
        catch { }

        await LoadLeaderboardAsync();
    }

    private async void ScopeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ScopeComboBox.SelectedItem is ComboBoxItem item)
        {
            var scope = item.Tag?.ToString();
            RegionPanel.Visibility = scope == "server" ? Visibility.Visible : Visibility.Collapsed;
        }
        await LoadLeaderboardAsync();
    }

    private async void RegionComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        await LoadLeaderboardAsync();
    }

    private async void PeriodComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        await LoadLeaderboardAsync();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        await LoadLeaderboardAsync();
    }

    private async Task LoadLeaderboardAsync()
    {
        if (!App.AuthService.IsLoggedIn) return;
        if (LoadingRing == null) return;

        LoadingRing.IsActive = true;
        LoadingRing.Visibility = Visibility.Visible;

        try
        {
            var period = (PeriodComboBox?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "alltime";
            var scope = (ScopeComboBox?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "global";

            List<LeaderboardEntry> entries;
            if (scope == "server" && RegionComboBox?.SelectedItem is ComboBoxItem regionItem)
            {
                var region = regionItem.Tag?.ToString() ?? "";
                entries = await App.LeaderboardService.GetServerLeaderboardAsync(region, period);
            }
            else
            {
                entries = await App.LeaderboardService.GetGlobalLeaderboardAsync(period);
            }

            LeaderboardList.ItemsSource = entries;

            var myRank = await App.LeaderboardService.GetMyRankAsync(period);
            MyRankText.Text = myRank?.Rank?.ToString() ?? "--";
            MyKillCountText.Text = myRank?.KillCount.ToString() ?? "0";
        }
        catch { }
        finally
        {
            LoadingRing.IsActive = false;
            LoadingRing.Visibility = Visibility.Collapsed;
        }
    }
}
