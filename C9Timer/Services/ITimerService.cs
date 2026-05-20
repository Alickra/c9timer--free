using C9Timer.Models;

namespace C9Timer.Services;

/// <summary>
/// BOSS 状态枚举
/// </summary>
public enum BossStatus
{
    /// <summary>已刷新，可击杀</summary>
    Spawned,
    /// <summary>即将刷新（预警时间内）</summary>
    Warning,
    /// <summary>等待中，冷却中</summary>
    Waiting
}

/// <summary>
/// BOSS 状态信息
/// </summary>
public class BossStatusInfo
{
    public Boss Boss { get; set; } = null!;
    public BossStatus Status { get; set; }
    public TimeSpan RemainingTime { get; set; }
    public DateTime? NextSpawnTime { get; set; }
}

/// <summary>
/// 状态变更事件参数
/// </summary>
public class BossStatusChangedEventArgs : EventArgs
{
    public Boss Boss { get; set; } = null!;
    public BossStatus OldStatus { get; set; }
    public BossStatus NewStatus { get; set; }
}

/// <summary>
/// 定时器服务接口
/// </summary>
public interface ITimerService
{
    /// <summary>
    /// 每秒触发，用于 UI 更新
    /// </summary>
    event EventHandler? Tick;

    /// <summary>
    /// BOSS 状态变更时触发（用于通知）
    /// </summary>
    event EventHandler<BossStatusChangedEventArgs>? BossStatusChanged;

    /// <summary>
    /// 启动定时器
    /// </summary>
    void Start();

    /// <summary>
    /// 停止定时器
    /// </summary>
    void Stop();

    /// <summary>
    /// 是否正在运行
    /// </summary>
    bool IsRunning { get; }

    /// <summary>
    /// 获取 BOSS 当前状态信息
    /// </summary>
    BossStatusInfo GetBossStatus(Boss boss);

    /// <summary>
    /// 获取所有 BOSS 状态信息
    /// </summary>
    List<BossStatusInfo> GetAllBossStatus(IEnumerable<Boss> bosses);

    /// <summary>
    /// 记录 BOSS 击杀
    /// </summary>
    Task KillBossAsync(Boss boss);

    /// <summary>
    /// 设置预警时间（分钟）
    /// </summary>
    int WarningMinutes { get; set; }
}
