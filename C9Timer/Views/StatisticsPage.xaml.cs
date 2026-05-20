using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using C9Timer.ViewModels;
using Windows.UI;

namespace C9Timer.Views;

public sealed partial class StatisticsPage : Page
{
    public BossListViewModel ViewModel => App.BossListViewModel;
    private string _lastTimelineHash = string.Empty;
    private string _lastTotalBoss = string.Empty;
    private string _lastTodayKills = string.Empty;
    private string _lastAvailable = string.Empty;

    public StatisticsPage()
    {
        this.InitializeComponent();
        this.Loaded += StatisticsPage_Loaded;
        this.Unloaded += StatisticsPage_Unloaded;
    }

    private void StatisticsPage_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateStatistics();
        App.TimerService.Tick += TimerService_Tick;
    }

    private void StatisticsPage_Unloaded(object sender, RoutedEventArgs e)
    {
        App.TimerService.Tick -= TimerService_Tick;
    }

    private void TimerService_Tick(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(() => UpdateStatistics());
    }

    private void UpdateStatistics()
    {
        var bosses = ViewModel.Bosses;

        var totalText = bosses.Count.ToString();
        if (TotalBossCount.Text != totalText)
            TotalBossCount.Text = totalText;

        var today = DateTime.Today;
        var todayKillsText = bosses.Count(b => b.LastKillTime?.Date == today).ToString();
        if (TodayKillCount.Text != todayKillsText)
            TodayKillCount.Text = todayKillsText;

        var availableText = bosses.Count(b => b.IsEnabled && IsSpawned(b)).ToString();
        if (AvailableCount.Text != availableText)
            AvailableCount.Text = availableText;

        UpdateTimeline();
    }

    private bool IsSpawned(C9Timer.Models.Boss boss)
    {
        if (boss.LastKillTime == null) return true;
        var nextSpawn = boss.LastKillTime.Value.AddMinutes(boss.RefreshInterval);
        return DateTime.Now >= nextSpawn;
    }

    private void UpdateTimeline()
    {
        var now = DateTime.Now;
        var twoHoursLater = now.AddHours(2);

        var entries = ViewModel.Bosses
            .Where(b => b.IsEnabled && b.LastKillTime != null)
            .Select(b => new
            {
                Boss = b,
                NextSpawn = b.LastKillTime!.Value.AddMinutes(b.RefreshInterval)
            })
            .Where(x => x.NextSpawn > now && x.NextSpawn <= twoHoursLater)
            .GroupBy(x => x.Boss.Id)
            .Select(g => g.First())
            .OrderBy(x => x.NextSpawn)
            .ToList();

        var hash = string.Join("|", entries.Select(x => $"{x.Boss.Id}:{x.NextSpawn:HHmm}"));
        if (hash == _lastTimelineHash) return;
        _lastTimelineHash = hash;

        var timeline = entries
            .Select(x => CreateTimelineItem(x.Boss, x.NextSpawn))
            .ToList();

        TimelineListView.ItemsSource = timeline;
    }

    private TimelineItem CreateTimelineItem(C9Timer.Models.Boss boss, DateTime nextSpawn)
    {
        var level = ViewModel.Levels.FirstOrDefault(l => l.Id == boss.LevelId);
        var item = new TimelineItem
        {
            Time = nextSpawn.ToString("HH:mm"),
            BossName = boss.Name,
            LevelColorBrush = new SolidColorBrush(ParseColor(level?.Color ?? "#808080")),
            StatusColorBrush = new SolidColorBrush(GetStatusColor(nextSpawn))
        };

        // 设置图标
        if (level != null && !string.IsNullOrEmpty(level.IconPath) && System.IO.File.Exists(level.IconPath))
        {
            try
            {
                item.IconSource = new BitmapImage(new Uri(level.IconPath));
                item.IconVisibility = Visibility.Visible;
            }
            catch
            {
                item.IconVisibility = Visibility.Collapsed;
            }
        }
        else
        {
            item.IconVisibility = Visibility.Collapsed;
        }

        return item;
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

    private Color GetStatusColor(DateTime nextSpawn)
    {
        var remaining = nextSpawn - DateTime.Now;
        if (remaining.TotalMinutes <= 5) 
            return Color.FromArgb(255, 255, 193, 7); // 即将刷新 - 黄色
        return Color.FromArgb(255, 158, 158, 158); // 等待中 - 灰色
    }

    private class TimelineItem
    {
        public string Time { get; set; } = string.Empty;
        public string BossName { get; set; } = string.Empty;
        public SolidColorBrush LevelColorBrush { get; set; } = new(Color.FromArgb(255, 128, 128, 128));
        public SolidColorBrush StatusColorBrush { get; set; } = new(Color.FromArgb(255, 128, 128, 128));
        public BitmapImage? IconSource { get; set; }
        public Visibility IconVisibility { get; set; } = Visibility.Collapsed;
    }

    private async void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        var bosses = ViewModel.Bosses.Where(b => b.LastKillTime != null).ToList();
        if (bosses.Count == 0)
        {
            var dialog = new ContentDialog
            {
                Title = "无数据",
                Content = "没有击杀记录可导出。",
                CloseButtonText = "确定",
                XamlRoot = this.XamlRoot,
                RequestedTheme = App.CurrentTheme
            };
            await dialog.ShowAsync();
            return;
        }

        var picker = new global::Windows.Storage.Pickers.FileSavePicker();
        picker.SuggestedStartLocation = global::Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary;
        picker.FileTypeChoices.Add("CSV 文件", [".csv"]);
        picker.SuggestedFileName = $"C9Timer_击杀记录_{DateTime.Now:yyyyMMdd}";

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.GetMainWindow());
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

        var file = await picker.PickSaveFileAsync();
        if (file == null) return;

        var maps = ViewModel.Maps;
        var levels = ViewModel.Levels;

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Boss名称,地图,等级,最后击杀时间,刷新间隔(分钟),下次刷新时间");

        foreach (var boss in bosses.OrderByDescending(b => b.LastKillTime))
        {
            var map = maps.FirstOrDefault(m => m.Id == boss.MapId);
            var level = levels.FirstOrDefault(l => l.Id == boss.LevelId);
            var nextSpawn = boss.LastKillTime!.Value.AddMinutes(boss.RefreshInterval);

            sb.AppendLine(string.Join(",",
                EscapeCsv(boss.Name),
                EscapeCsv(map?.Name ?? ""),
                EscapeCsv(level?.Name ?? ""),
                boss.LastKillTime.Value.ToString("yyyy-MM-dd HH:mm:ss"),
                boss.RefreshInterval,
                nextSpawn.ToString("yyyy-MM-dd HH:mm:ss")));
        }

        // UTF-8 BOM for Excel
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(
            System.Text.Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        await global::Windows.Storage.FileIO.WriteBytesAsync(file, bytes);
    }

    private static string EscapeCsv(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }
}
