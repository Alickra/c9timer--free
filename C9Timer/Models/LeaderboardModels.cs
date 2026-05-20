using System.Text.Json.Serialization;

namespace C9Timer.Models;

public class LeaderboardEntry
{
    [JsonPropertyName("rank")]
    public int Rank { get; set; }

    [JsonPropertyName("userId")]
    public string UserId { get; set; } = string.Empty;

    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;

    [JsonPropertyName("avatarUrl")]
    public string? AvatarUrl { get; set; }

    [JsonPropertyName("killCount")]
    public int KillCount { get; set; }
}

public class LeaderboardResponse
{
    [JsonPropertyName("entries")]
    public List<LeaderboardEntry> Entries { get; set; } = new();

    [JsonPropertyName("period")]
    public string Period { get; set; } = "alltime";
}

public class MyRankResponse
{
    [JsonPropertyName("rank")]
    public int? Rank { get; set; }

    [JsonPropertyName("killCount")]
    public int KillCount { get; set; }
}
