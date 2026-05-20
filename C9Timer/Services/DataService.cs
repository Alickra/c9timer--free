using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using C9Timer.Models;

namespace C9Timer.Services;

public class DataService : IDataService
{
    private readonly string _dataPath;
    private readonly string _defaultConfigPath;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly SemaphoreSlim _fileLock = new(1, 1);

    public DataService()
    {
        var appPath = AppContext.BaseDirectory;
        _dataPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "C9Timer", "Data");
        _defaultConfigPath = Path.Combine(appPath, "Assets", "Config");

        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver()
        };

        EnsureDataDirectoryExists();
    }

    private void EnsureDataDirectoryExists()
    {
        if (!Directory.Exists(_dataPath))
        {
            Directory.CreateDirectory(_dataPath);
        }
    }

    /// <summary>
    /// 从嵌入式资源读取默认配置内容（兜底方案）
    /// </summary>
    private static string? ReadEmbeddedResource(string fileName)
    {
        var assembly = Assembly.GetExecutingAssembly();
        // 嵌入式资源名格式: C9Timer.Assets.Config.default_xxx.json
        var resourceName = $"C9Timer.Assets.Config.{fileName}";

        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream == null) return null;

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// 获取默认配置内容：优先从文件系统读，读不到则从嵌入式资源兜底
    /// </summary>
    private async Task<string?> GetDefaultContentAsync(string defaultFileName)
    {
        // 1. 尝试文件系统
        var defaultFile = Path.Combine(_defaultConfigPath, defaultFileName);
        if (File.Exists(defaultFile))
        {
            return await File.ReadAllTextAsync(defaultFile);
        }

        // 2. 兜底：嵌入式资源
        return ReadEmbeddedResource(defaultFileName);
    }

    private async Task<T> LoadOrCopyDefaultAsync<T>(string fileName, Func<T> createDefault) where T : class
    {
        await _fileLock.WaitAsync();
        try
        {
            var userFile = Path.Combine(_dataPath, fileName);
            var defaultFileName = $"default_{fileName}";

            if (!File.Exists(userFile))
            {
                // 用户文件不存在，从默认配置初始化
                var defaultContent = await GetDefaultContentAsync(defaultFileName);
                if (defaultContent != null)
                {
                    await File.WriteAllTextAsync(userFile, defaultContent);
                }
                else
                {
                    // 默认配置也找不到，创建空默认
                    var defaultData = createDefault();
                    var json = JsonSerializer.Serialize(defaultData, _jsonOptions);
                    await File.WriteAllTextAsync(userFile, json);
                    return defaultData;
                }
            }

            var content = await File.ReadAllTextAsync(userFile);
            return JsonSerializer.Deserialize<T>(content, _jsonOptions) ?? createDefault();
        }
        finally
        {
            _fileLock.Release();
        }
    }

    private async Task SaveAsync<T>(string fileName, T data)
    {
        await _fileLock.WaitAsync();
        try
        {
            var filePath = Path.Combine(_dataPath, fileName);
            var json = JsonSerializer.Serialize(data, _jsonOptions);
            await File.WriteAllTextAsync(filePath, json);
        }
        finally
        {
            _fileLock.Release();
        }
    }

    private async Task ResetToDefaultAsync(string fileName)
    {
        await _fileLock.WaitAsync();
        try
        {
            var userFile = Path.Combine(_dataPath, fileName);
            var defaultFileName = $"default_{fileName}";

            // 这里不能用 await（已在锁内），同步读嵌入式资源即可
            var defaultFile = Path.Combine(_defaultConfigPath, defaultFileName);
            if (File.Exists(defaultFile))
            {
                var defaultContent = await File.ReadAllBytesAsync(defaultFile);
                await File.WriteAllBytesAsync(userFile, defaultContent);
            }
            else
            {
                // 兜底：嵌入式资源
                var content = ReadEmbeddedResource(defaultFileName);
                if (content != null)
                {
                    await File.WriteAllTextAsync(userFile, content);
                }
            }
        }
        finally
        {
            _fileLock.Release();
        }
    }

    public async Task<List<BossLevel>> LoadLevelsAsync()
    {
        var data = await LoadOrCopyDefaultAsync("levels.json", () => new LevelsData());
        if (data.Levels.Count == 0)
        {
            await ResetToDefaultAsync("levels.json");
            data = await LoadOrCopyDefaultAsync("levels.json", () => new LevelsData());
        }
        return data.Levels;
    }

    public async Task<List<Map>> LoadMapsAsync()
    {
        var data = await LoadOrCopyDefaultAsync("maps.json", () => new MapsData());
        if (data.Maps.Count == 0)
        {
            await ResetToDefaultAsync("maps.json");
            data = await LoadOrCopyDefaultAsync("maps.json", () => new MapsData());
        }
        return data.Maps;
    }

    public async Task<List<Boss>> LoadBossesAsync()
    {
        var data = await LoadOrCopyDefaultAsync("bosses.json", () => new BossesData());
        if (data.Bosses.Count == 0)
        {
            await ResetToDefaultAsync("bosses.json");
            data = await LoadOrCopyDefaultAsync("bosses.json", () => new BossesData());
        }
        return data.Bosses;
    }

    public async Task<AppSettings> LoadSettingsAsync()
    {
        return await LoadOrCopyDefaultAsync("settings.json", () => new AppSettings());
    }

    public async Task SaveLevelsAsync(List<BossLevel> levels)
    {
        await SaveAsync("levels.json", new LevelsData { Levels = levels });
    }

    public async Task SaveMapsAsync(List<Map> maps)
    {
        await SaveAsync("maps.json", new MapsData { Maps = maps });
    }

    public async Task SaveBossesAsync(List<Boss> bosses)
    {
        await SaveAsync("bosses.json", new BossesData { Bosses = bosses });
    }

    public async Task SaveSettingsAsync(AppSettings settings)
    {
        await SaveAsync("settings.json", settings);
    }

    public async Task ResetLevelsToDefaultAsync()
    {
        await ResetToDefaultAsync("levels.json");
    }

    public async Task ResetMapsToDefaultAsync()
    {
        await ResetToDefaultAsync("maps.json");
    }

    public async Task ResetBossesToDefaultAsync()
    {
        await ResetToDefaultAsync("bosses.json");
    }

    public async Task ResetSettingsToDefaultAsync()
    {
        await ResetToDefaultAsync("settings.json");
    }
}
