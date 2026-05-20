namespace C9Timer.Services;

/// <summary>
/// 通知服务接口
/// </summary>
public interface INotificationService
{
    /// <summary>
    /// 显示 Boss 刷新提醒通知
    /// </summary>
    /// <param name="bossName">Boss 名称</param>
    /// <param name="mapName">地图名称</param>
    /// <param name="remainingMinutes">剩余分钟数</param>
    void ShowBossWarning(string bossName, string mapName, int remainingMinutes);

    /// <summary>
    /// 显示 Boss 已刷新通知
    /// </summary>
    /// <param name="bossName">Boss 名称</param>
    /// <param name="mapName">地图名称</param>
    void ShowBossSpawned(string bossName, string mapName);

    /// <summary>
    /// 显示普通通知
    /// </summary>
    /// <param name="title">标题</param>
    /// <param name="message">消息内容</param>
    void ShowNotification(string title, string message);
}
