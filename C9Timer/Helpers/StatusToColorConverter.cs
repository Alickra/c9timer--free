using Microsoft.UI.Xaml.Data;
using Microsoft.UI;
using Windows.UI;
using C9Timer.Services;

namespace C9Timer.Helpers;

/// <summary>
/// Boss 状态到颜色的转换器
/// </summary>
public class StatusToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is BossStatus status)
        {
            return status switch
            {
                BossStatus.Spawned => Color.FromArgb(255, 76, 175, 80),   // #4caf50
                BossStatus.Warning => Color.FromArgb(255, 240, 178, 50),  // #f0b232
                BossStatus.Waiting => Color.FromArgb(255, 158, 158, 158), // #9e9e9e
                _ => Color.FromArgb(255, 158, 158, 158)
            };
        }
        return Color.FromArgb(255, 158, 158, 158);
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        throw new NotImplementedException();
    }
}
