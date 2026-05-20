using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace C9Timer.Models;

public class Boss : INotifyPropertyChanged
{
    private string _id = string.Empty;
    private string _name = string.Empty;
    private string _mapId = string.Empty;
    private string _levelId = string.Empty;
    private int _refreshInterval;
    private string _description = string.Empty;
    private DateTime? _lastKillTime;
    private int _sortOrder;
    private bool _isEnabled = true;

    public event PropertyChangedEventHandler? PropertyChanged;

    [JsonPropertyName("id")]
    public string Id
    {
        get => _id;
        set => SetProperty(ref _id, value);
    }

    [JsonPropertyName("name")]
    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    [JsonPropertyName("mapId")]
    public string MapId
    {
        get => _mapId;
        set => SetProperty(ref _mapId, value);
    }

    [JsonPropertyName("levelId")]
    public string LevelId
    {
        get => _levelId;
        set => SetProperty(ref _levelId, value);
    }

    [JsonPropertyName("refreshInterval")]
    public int RefreshInterval
    {
        get => _refreshInterval;
        set => SetProperty(ref _refreshInterval, value);
    }

    [JsonPropertyName("description")]
    public string Description
    {
        get => _description;
        set => SetProperty(ref _description, value);
    }

    [JsonPropertyName("lastKillTime")]
    public DateTime? LastKillTime
    {
        get => _lastKillTime;
        set => SetProperty(ref _lastKillTime, value);
    }

    [JsonPropertyName("sortOrder")]
    public int SortOrder
    {
        get => _sortOrder;
        set => SetProperty(ref _sortOrder, value);
    }

    [JsonPropertyName("isEnabled")]
    public bool IsEnabled
    {
        get => _isEnabled;
        set => SetProperty(ref _isEnabled, value);
    }

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
