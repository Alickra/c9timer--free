namespace C9Timer.Services;

/// <summary>
/// 日志击杀事件参数
/// </summary>
public class LogKillDetectedEventArgs : EventArgs
{
    /// <summary>击杀时间（日志中的时间）</summary>
    public TimeSpan LogTime { get; set; }

    /// <summary>年份等级（十万/百万/千万/亿万）</summary>
    public string YearLevel { get; set; } = string.Empty;

    /// <summary>魂兽名称</summary>
    public string MonsterName { get; set; } = string.Empty;

    /// <summary>金币数量</summary>
    public double Gold { get; set; }
}

/// <summary>
/// 日志监听服务接口
/// </summary>
public interface ILogWatcherService : IDisposable
{
    /// <summary>
    /// 检测到击杀事件时触发
    /// </summary>
    event EventHandler<LogKillDetectedEventArgs>? KillDetected;

    /// <summary>
    /// 服务状态变更时触发
    /// </summary>
    event EventHandler<string>? StatusChanged;

    /// <summary>
    /// 是否正在监听
    /// </summary>
    bool IsWatching { get; }

    /// <summary>
    /// 当前状态描述
    /// </summary>
    string CurrentStatus { get; }

    /// <summary>
    /// 启动日志监听
    /// </summary>
    void Start(string logDirectory, string processName);

    /// <summary>
    /// 停止日志监听
    /// </summary>
    void Stop();
}
