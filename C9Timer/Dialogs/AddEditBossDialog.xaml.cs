using Microsoft.UI.Xaml.Controls;
using C9Timer.Models;

namespace C9Timer.Dialogs;

public sealed partial class AddEditBossDialog : ContentDialog
{
    private readonly List<Map> _maps;
    private readonly List<BossLevel> _levels;
    private readonly Boss? _existingBoss;

    public Boss? Boss { get; private set; }

    public AddEditBossDialog(List<Map> maps, List<BossLevel> levels, Boss? existingBoss = null)
    {
        this.InitializeComponent();
        
        // 应用当前主题
        this.RequestedTheme = App.CurrentTheme;
        
        _maps = maps;
        _levels = levels;
        _existingBoss = existingBoss;

        LoadComboBoxes();

        if (_existingBoss != null)
        {
            Title = "编辑BOSS";
            LoadExistingBoss();
        }
    }

    private void LoadComboBoxes()
    {
        MapComboBox.ItemsSource = _maps;
        MapComboBox.DisplayMemberPath = "Name";
        if (_maps.Count > 0) MapComboBox.SelectedIndex = 0;

        LevelComboBox.ItemsSource = _levels;
        LevelComboBox.DisplayMemberPath = "Name";
        if (_levels.Count > 0) LevelComboBox.SelectedIndex = 0;
    }

    private void LoadExistingBoss()
    {
        if (_existingBoss == null) return;

        NameTextBox.Text = _existingBoss.Name;
        RefreshIntervalBox.Value = _existingBoss.RefreshInterval;
        DescriptionTextBox.Text = _existingBoss.Description;

        var mapIndex = _maps.FindIndex(m => m.Id == _existingBoss.MapId);
        if (mapIndex >= 0) MapComboBox.SelectedIndex = mapIndex;

        var levelIndex = _levels.FindIndex(l => l.Id == _existingBoss.LevelId);
        if (levelIndex >= 0) LevelComboBox.SelectedIndex = levelIndex;
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (string.IsNullOrWhiteSpace(NameTextBox.Text))
        {
            args.Cancel = true;
            return;
        }

        var selectedMap = MapComboBox.SelectedItem as Map;
        var selectedLevel = LevelComboBox.SelectedItem as BossLevel;

        if (selectedMap == null || selectedLevel == null)
        {
            args.Cancel = true;
            return;
        }

        if (_existingBoss != null)
        {
            _existingBoss.Name = NameTextBox.Text.Trim();
            _existingBoss.MapId = selectedMap.Id;
            _existingBoss.LevelId = selectedLevel.Id;
            _existingBoss.RefreshInterval = (int)RefreshIntervalBox.Value;
            _existingBoss.Description = DescriptionTextBox.Text?.Trim() ?? string.Empty;
            Boss = _existingBoss;
        }
        else
        {
            Boss = new Boss
            {
                Name = NameTextBox.Text.Trim(),
                MapId = selectedMap.Id,
                LevelId = selectedLevel.Id,
                RefreshInterval = (int)RefreshIntervalBox.Value,
                Description = DescriptionTextBox.Text?.Trim() ?? string.Empty,
                IsEnabled = true
            };
        }
    }
}
