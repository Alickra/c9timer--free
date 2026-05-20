using System.Diagnostics;
using System.Net.Http.Json;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace C9Timer.Services;

public class UpdateService
{
    private readonly HttpClient _httpClient;
    private readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    public string CurrentVersion { get; }

    public UpdateService()
    {
        _httpClient = new HttpClient
        {
            BaseAddress = new Uri(AuthService.ServerUrl),
            Timeout = TimeSpan.FromSeconds(30)
        };
        var rawVersion = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)
            ?? "1.0.0";
        CurrentVersion = rawVersion.Split('+')[0];
    }

    public async Task<UpdateInfo?> CheckForUpdateAsync()
    {
        try
        {
            var arch = RuntimeInformation.ProcessArchitecture switch
            {
                Architecture.X64 => "x64",
                Architecture.X86 => "x86",
                Architecture.Arm64 => "arm64",
                _ => "x64"
            };

            var response = await _httpClient.GetAsync(
                $"/api/update/check?version={Uri.EscapeDataString(CurrentVersion)}&arch={arch}");
            if (!response.IsSuccessStatusCode) return null;

            var result = await response.Content.ReadFromJsonAsync<UpdateCheckResult>(_jsonOptions);
            if (result == null || !result.Update) return null;

            return new UpdateInfo
            {
                Version = result.Version ?? "",
                Changelog = result.Changelog ?? "",
                DownloadUrl = result.DownloadUrl ?? "",
                Filename = result.Filename ?? ""
            };
        }
        catch
        {
            return null;
        }
    }

    public async Task<string?> DownloadUpdateAsync(UpdateInfo info, IProgress<double>? progress = null)
    {
        try
        {
            var response = await _httpClient.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead);
            if (!response.IsSuccessStatusCode) return null;

            var totalBytes = response.Content.Headers.ContentLength ?? -1;
            var tempDir = Path.Combine(Path.GetTempPath(), "C9Timer_Update");
            Directory.CreateDirectory(tempDir);
            var filePath = Path.Combine(tempDir, info.Filename);

            using var stream = await response.Content.ReadAsStreamAsync();
            using var fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None);

            var buffer = new byte[81920];
            long totalRead = 0;
            int bytesRead;
            while ((bytesRead = await stream.ReadAsync(buffer)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead));
                totalRead += bytesRead;
                if (totalBytes > 0)
                    progress?.Report((double)totalRead / totalBytes);
            }

            return filePath;
        }
        catch
        {
            return null;
        }
    }

    public static void LaunchSetupAndExit(string setupPath)
    {
        var bat = Path.Combine(Path.GetTempPath(), "C9Timer_Update", "update.bat");
        File.WriteAllText(bat,
            $"""
            @echo off
            timeout /t 2 /nobreak >nul
            start "" "{setupPath}" /SILENT
            del "%~f0"
            """);

        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c \"{bat}\"",
            CreateNoWindow = true,
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Hidden
        });

        Environment.Exit(0);
    }
}

public class UpdateInfo
{
    public string Version { get; set; } = "";
    public string Changelog { get; set; } = "";
    public string DownloadUrl { get; set; } = "";
    public string Filename { get; set; } = "";
}

file class UpdateCheckResult
{
    public bool Update { get; set; }
    public string? Version { get; set; }
    public string? Changelog { get; set; }
    public string? DownloadUrl { get; set; }
    public string? Filename { get; set; }
}
