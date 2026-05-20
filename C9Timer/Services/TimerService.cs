using System.Collections.Concurrent;
using C9Timer.Models;

namespace C9Timer.Services;

/// <summary>
/// BOSS 倒计时服务实现
/// </summary>
public class TimerService : ITimerService, IDisposable
{
    private readonly IDataService _dataService;
    private readonly INotificationService? _notificationService;
    private readonly PeriodicTimer _timer;
    private readonly ConcurrentDictionary<string, BossStatus> _lastStatusMap = new();
    private readonly ConcurrentDictionary<string, bool> _warningNotifiedMap = new();
    private CancellationTokenSource? _cts;
    private Task? _timerTask;
    private bool _disposed;
    private List<Map> _maps = new();

    public event EventHandler? Tick;
    public event EventHandler<BossStatusChangedEventArgs>? BossStatusChanged;

    public bool IsRunning { get; private set; }
    public int WarningMinutes { get; set; } = 5;

    private bool _mapsLoaded;

    public TimerService(IDataService dataService, INotificationService? notificationService = null)
    {
        _dataService = dataService;
        _notificationService = notificationService;
        _timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
    }

    private async Task EnsureMapsLoadedAsync()
    {
        if (_mapsLoaded) return;
        try
        {
            _maps = await _dataService.LoadMapsAsync();
            _mapsLoaded = true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"加载地图数据失败: {ex.Message}");
        }
    }

    private async Task LoadMapsAsync()
    {
        try
        {
            _maps = await _dataService.LoadMapsAsync();
            _mapsLoaded = true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"加载地图数据失败: {ex.Message}");
        }
    }

    private string GetMapName(string mapId)
    {
        return _maps.FirstOrDefault(m => m.Id == mapId)?.Name ?? "未知地图";
    }

    public void Start()
    {
        if (IsRunning) return;

        _cts = new CancellationTokenSource();
        IsRunning = true;
        _timerTask = RunTimerAsync(_cts.Token);
    }

    public void Stop()
    {
        if (!IsRunning) return;

        _cts?.Cancel();
        IsRunning = false;
    }

    private async Task RunTimerAsync(CancellationToken cancellationToken)
    {
        // 确保地图数据在第一次 Tick 前加载
        await EnsureMapsLoadedAsync();
        
        try
        {
            while (await _timer.WaitForNextTickAsync(cancellationToken))
            {
                // 触发 Tick 事件，UI 层订阅此事件更新界面
                Tick?.Invoke(this, EventArgs.Empty);
            }
        }
        catch (OperationCanceledException)
        {
            // 正常取消，忽略
        }
    }

    public BossStatusInfo GetBossStatus(Boss boss)
    {
        var now = DateTime.Now;
        var info = new BossStatusInfo { Boss = boss };

        if (boss.LastKillTime == null)
        {
            // 从未击杀，视为已刷新
            info.Status = BossStatus.Spawned;
            info.RemainingTime = TimeSpan.Zero;
            info.NextSpawnTime = null;
        }
        else
        {
            var nextSpawn = boss.LastKillTime.Value.AddMinutes(boss.RefreshInterval);
            info.NextSpawnTime = nextSpawn;
            var remaining = nextSpawn - now;

            if (remaining <= TimeSpan.Zero)
            {
                info.Status = BossStatus.Spawned;
                info.RemainingTime = TimeSpan.Zero;
            }
            else if (remaining.TotalMinutes <= WarningMinutes)
            {
                info.Status = BossStatus.Warning;
                info.RemainingTime = remaining;
            }
            else
            {
                info.Status = BossStatus.Waiting;
                info.RemainingTime = remaining;
            }
        }

        // 检查状态变更
        CheckAndNotifyStatusChange(boss, info.Status);

        return info;
    }

    public List<BossStatusInfo> GetAllBossStatus(IEnumerable<Boss> bosses)
    {
        return bosses.Select(GetBossStatus).ToList();
    }

    private void CheckAndNotifyStatusChange(Boss boss, BossStatus newStatus)
    {
        var oldStatus = _lastStatusMap.GetValueOrDefault(boss.Id, BossStatus.Waiting);
        
        if (oldStatus != newStatus)
        {
            _lastStatusMap[boss.Id] = newStatus;
            
            BossStatusChanged?.Invoke(this, new BossStatusChangedEventArgs
            {
                Boss = boss,
                OldStatus = oldStatus,
                NewStatus = newStatus
            });

            // 发送通知
            if (_notificationService != null)
            {
                var mapName = GetMapName(boss.MapId);
                
                // Boss 进入警告状态（即将刷新）
                if (newStatus == BossStatus.Warning && oldStatus != BossStatus.Warning)
                {
                    // 确保每次进入警告状态只通知一次
                    if (!_warningNotifiedMap.GetValueOrDefault(boss.Id, false))
                    {
                        _notificationService.ShowBossWarning(boss.Name, mapName, WarningMinutes);
                        _warningNotifiedMap[boss.Id] = true;
                    }
                }
                // Boss 已刷新
                else if (newStatus == BossStatus.Spawned && oldStatus != BossStatus.Spawned)
                {
                    _notificationService.ShowBossSpawned(boss.Name, mapName);
                    // 重置警告通知标记
                    _warningNotifiedMap[boss.Id] = false;
                }
                // 离开警告状态但未刷新（可能是用户击杀了）
                else if (oldStatus == BossStatus.Warning && newStatus == BossStatus.Waiting)
                {
                    _warningNotifiedMap[boss.Id] = false;
                }
            }
        }
    }

    public async Task KillBossAsync(Boss boss)
    {
        boss.LastKillTime = DateTime.Now;
        
        // 重置状态缓存，下次计算时会重新判断
        _lastStatusMap[boss.Id] = BossStatus.Waiting;
        // 重置警告通知标记
        _warningNotifiedMap[boss.Id] = false;
        
        // 保存到文件
        var bosses = await _dataService.LoadBossesAsync();
        var target = bosses.FirstOrDefault(b => b.Id == boss.Id);
        if (target != null)
        {
            target.LastKillTime = boss.LastKillTime;
            await _dataService.SaveBossesAsync(bosses);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        
        Stop();
        _timer.Dispose();
        _cts?.Dispose();
        _disposed = true;
    }
}
