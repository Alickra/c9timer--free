using System.Diagnostics;

namespace C9Timer.Services;

/// <summary>
/// 崩溃日志记录器 - 将异常信息写入 Data/logs/error/ 目录
/// </summary>
public static class CrashLogger
{
    private static readonly string LogDirectory;

    static CrashLogger()
    {
        LogDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "C9Timer", "Data", "logs", "error");
        try
        {
            if (!Directory.Exists(LogDirectory))
                Directory.CreateDirectory(LogDirectory);
        }
        catch
        {
            // 如果连日志目录都创建不了，就只能放弃了
        }
    }

    public static void Log(string source, Exception ex)
    {
        try
        {
            var timestamp = DateTime.Now.ToString("yyyyMMddHHmmss");
            var fileName = $"{timestamp}.log";
            var filePath = Path.Combine(LogDirectory, fileName);

            var content = $"""
                时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}
                来源: {source}
                异常类型: {ex.GetType().FullName}
                消息: {ex.Message}
                堆栈:
                {ex.StackTrace}
                """;

            if (ex.InnerException != null)
            {
                content += $"""

                --- 内部异常 ---
                异常类型: {ex.InnerException.GetType().FullName}
                消息: {ex.InnerException.Message}
                堆栈:
                {ex.InnerException.StackTrace}
                """;
            }

            File.WriteAllText(filePath, content);
            Debug.WriteLine($"[CrashLogger] 已写入日志: {filePath}");
        }
        catch (Exception logEx)
        {
            Debug.WriteLine($"[CrashLogger] 写入日志失败: {logEx.Message}");
        }
    }

    public static void Log(string source, string message)
    {
        try
        {
            var timestamp = DateTime.Now.ToString("yyyyMMddHHmmss");
            var fileName = $"{timestamp}.log";
            var filePath = Path.Combine(LogDirectory, fileName);

            var content = $"""
                时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}
                来源: {source}
                消息: {message}
                """;

            File.WriteAllText(filePath, content);
        }
        catch
        {
            // 静默失败
        }
    }
}
