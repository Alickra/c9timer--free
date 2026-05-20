using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI;

namespace C9Timer.Helpers;

/// <summary>
/// 将等级ID转换为对应的图标
/// </summary>
public class LevelIconConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, string language)
    {
        try
        {
            if (value is string levelId && !string.IsNullOrEmpty(levelId))
            {
                var levels = App.BossListViewModel?.Levels;
                if (levels == null) return null;
                
                var level = levels.FirstOrDefault(l => l.Id == levelId);
                if (level != null && !string.IsNullOrEmpty(level.IconPath) && System.IO.File.Exists(level.IconPath))
                {
                    return new BitmapImage(new Uri(level.IconPath));
                }
            }
        }
        catch
        {
            // 忽略转换错误
        }
        return null;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// 将等级ID转换为图标可见性
/// </summary>
public class LevelIconVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        try
        {
            if (value is string levelId && !string.IsNullOrEmpty(levelId))
            {
                var levels = App.BossListViewModel?.Levels;
                if (levels == null) return Visibility.Collapsed;
                
                var level = levels.FirstOrDefault(l => l.Id == levelId);
                if (level != null && !string.IsNullOrEmpty(level.IconPath) && System.IO.File.Exists(level.IconPath))
                {
                    return Visibility.Visible;
                }
            }
        }
        catch
        {
            // 忽略转换错误
        }
        return Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// 将颜色字符串转换为 SolidColorBrush
/// </summary>
public class StringToColorBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is string colorHex && !string.IsNullOrEmpty(colorHex))
        {
            return new SolidColorBrush(ParseColor(colorHex));
        }
        return new SolidColorBrush(Color.FromArgb(255, 128, 128, 128));
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        throw new NotImplementedException();
    }

    private static Color ParseColor(string hex)
    {
        hex = hex.TrimStart('#');
        if (hex.Length == 6)
        {
            return Color.FromArgb(255,
                byte.Parse(hex.Substring(0, 2), System.Globalization.NumberStyles.HexNumber),
                byte.Parse(hex.Substring(2, 2), System.Globalization.NumberStyles.HexNumber),
                byte.Parse(hex.Substring(4, 2), System.Globalization.NumberStyles.HexNumber));
        }
        return Color.FromArgb(255, 128, 128, 128);
    }
}
