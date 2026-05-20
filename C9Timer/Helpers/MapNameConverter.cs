using Microsoft.UI.Xaml.Data;

namespace C9Timer.Helpers;

/// <summary>
/// 将 MapId 转换为地图名称
/// </summary>
public class MapNameConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is not string mapId || string.IsNullOrEmpty(mapId))
        {
            return "未知地图";
        }

        var maps = App.BossListViewModel?.Maps;
        if (maps == null || maps.Count == 0)
        {
            return "未知地图";
        }

        var map = maps.FirstOrDefault(m => m.Id == mapId);
        return map?.Name ?? "未知地图";
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        throw new NotImplementedException();
    }
}
