using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI;
using Windows.Storage.Pickers;
using C9Timer.Models;

namespace C9Timer.Dialogs;

public sealed partial class AddEditLevelDialog : ContentDialog
{
    private readonly BossLevel? _existingLevel;
    private string _selectedColor = "#808080";
    private string _selectedIconPath = string.Empty;

    public BossLevel? Level { get; private set; }

    public AddEditLevelDialog(BossLevel? existingLevel = null)
    {
        this.InitializeComponent();
        
        // 应用当前主题
        this.RequestedTheme = App.CurrentTheme;
        
        _existingLevel = existingLevel;

        if (_existingLevel != null)
        {
            Title = "编辑等级";
            LoadExistingLevel();
        }
    }

    private void LoadExistingLevel()
    {
        if (_existingLevel == null) return;

        NameTextBox.Text = _existingLevel.Name;
        PriorityBox.Value = _existingLevel.Priority;
        _selectedColor = _existingLevel.Color;
        _selectedIconPath = _existingLevel.IconPath;

        UpdateColorPreview();
        UpdateIconPreview();
    }

    private void UpdateColorPreview()
    {
        try
        {
            var color = ParseColor(_selectedColor);
            ColorPreview.Background = new SolidColorBrush(color);
            LevelColorPicker.Color = color;
        }
        catch
        {
            ColorPreview.Background = new SolidColorBrush(Microsoft.UI.Colors.Gray);
        }
    }

    private void UpdateIconPreview()
    {
        if (string.IsNullOrEmpty(_selectedIconPath) || !System.IO.File.Exists(_selectedIconPath))
        {
            IconImage.Source = null;
            IconPathText.Text = "未选择";
            return;
        }

        try
        {
            var bitmap = new BitmapImage(new Uri(_selectedIconPath));
            IconImage.Source = bitmap;
            IconPathText.Text = System.IO.Path.GetFileName(_selectedIconPath);
        }
        catch
        {
            IconImage.Source = null;
            IconPathText.Text = "加载失败";
        }
    }

    private global::Windows.UI.Color ParseColor(string hex)
    {
        hex = hex.TrimStart('#');
        if (hex.Length == 6)
        {
            return global::Windows.UI.Color.FromArgb(255,
                byte.Parse(hex.Substring(0, 2), System.Globalization.NumberStyles.HexNumber),
                byte.Parse(hex.Substring(2, 2), System.Globalization.NumberStyles.HexNumber),
                byte.Parse(hex.Substring(4, 2), System.Globalization.NumberStyles.HexNumber));
        }
        return Microsoft.UI.Colors.Gray;
    }

    private void LevelColorPicker_ColorChanged(ColorPicker sender, ColorChangedEventArgs args)
    {
        ColorPreview.Background = new SolidColorBrush(args.NewColor);
    }

    private void ConfirmColor_Click(object sender, RoutedEventArgs e)
    {
        var color = LevelColorPicker.Color;
        _selectedColor = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        UpdateColorPreview();
        ColorPickerFlyout.Hide();
    }

    private async void SelectIcon_Click(object sender, RoutedEventArgs e)
    {
        System.Diagnostics.Debug.WriteLine("=== SelectIcon_Click 开始 ===");
        
        try
        {
            var mainWindow = App.GetMainWindow();
            System.Diagnostics.Debug.WriteLine($"MainWindow: {(mainWindow != null ? "已获取" : "null")}");
            
            if (mainWindow == null)
            {
                System.Diagnostics.Debug.WriteLine("错误: MainWindow 为 null");
                IconPathText.Text = "错误: 窗口未初始化";
                return;
            }

            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(mainWindow);
            System.Diagnostics.Debug.WriteLine($"窗口句柄: {hwnd}");
            
            if (hwnd == 0)
            {
                System.Diagnostics.Debug.WriteLine("错误: 窗口句柄为 0");
                IconPathText.Text = "错误: 无法获取窗口";
                return;
            }

            var picker = new FileOpenPicker();
            picker.SuggestedStartLocation = PickerLocationId.PicturesLibrary;
            picker.FileTypeFilter.Add(".png");
            picker.FileTypeFilter.Add(".jpg");
            picker.FileTypeFilter.Add(".jpeg");
            picker.FileTypeFilter.Add(".ico");
            picker.FileTypeFilter.Add(".bmp");

            System.Diagnostics.Debug.WriteLine("初始化 FileOpenPicker...");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

            System.Diagnostics.Debug.WriteLine("打开文件选择器...");
            var file = await picker.PickSingleFileAsync();
            
            System.Diagnostics.Debug.WriteLine($"选择结果: {(file != null ? file.Path : "取消")}");
            
            if (file != null)
            {
                _selectedIconPath = file.Path;
                UpdateIconPreview();
                System.Diagnostics.Debug.WriteLine("图标已更新");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"选择图标异常: {ex.GetType().Name}");
            System.Diagnostics.Debug.WriteLine($"异常消息: {ex.Message}");
            System.Diagnostics.Debug.WriteLine($"堆栈跟踪: {ex.StackTrace}");
            IconPathText.Text = $"错误: {ex.Message}";
        }
        
        System.Diagnostics.Debug.WriteLine("=== SelectIcon_Click 结束 ===");
    }

    private void ClearIcon_Click(object sender, RoutedEventArgs e)
    {
        _selectedIconPath = string.Empty;
        UpdateIconPreview();
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (string.IsNullOrWhiteSpace(NameTextBox.Text))
        {
            args.Cancel = true;
            return;
        }

        if (_existingLevel != null)
        {
            _existingLevel.Name = NameTextBox.Text.Trim();
            _existingLevel.Color = _selectedColor;
            _existingLevel.IconPath = _selectedIconPath;
            _existingLevel.Priority = (int)PriorityBox.Value;
            Level = _existingLevel;
        }
        else
        {
            Level = new BossLevel
            {
                Name = NameTextBox.Text.Trim(),
                Color = _selectedColor,
                IconPath = _selectedIconPath,
                Priority = (int)PriorityBox.Value
            };
        }
    }
}
