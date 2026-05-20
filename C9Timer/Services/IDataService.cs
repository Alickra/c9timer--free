using C9Timer.Models;

namespace C9Timer.Services;

public interface IDataService
{
    Task<List<BossLevel>> LoadLevelsAsync();
    Task<List<Map>> LoadMapsAsync();
    Task<List<Boss>> LoadBossesAsync();
    Task<AppSettings> LoadSettingsAsync();

    Task SaveLevelsAsync(List<BossLevel> levels);
    Task SaveMapsAsync(List<Map> maps);
    Task SaveBossesAsync(List<Boss> bosses);
    Task SaveSettingsAsync(AppSettings settings);

    Task ResetLevelsToDefaultAsync();
    Task ResetMapsToDefaultAsync();
    Task ResetBossesToDefaultAsync();
    Task ResetSettingsToDefaultAsync();
}
