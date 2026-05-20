using System.Text.Json.Serialization;

namespace C9Timer.Models;

public class LevelsData
{
    [JsonPropertyName("levels")]
    public List<BossLevel> Levels { get; set; } = new();
}

public class MapsData
{
    [JsonPropertyName("maps")]
    public List<Map> Maps { get; set; } = new();
}

public class BossesData
{
    [JsonPropertyName("bosses")]
    public List<Boss> Bosses { get; set; } = new();
}
