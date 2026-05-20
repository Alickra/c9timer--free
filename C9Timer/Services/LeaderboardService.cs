using System.Net.Http.Json;
using System.Text.Json;
using C9Timer.Models;

namespace C9Timer.Services;

public class LeaderboardService
{
    private readonly AuthService _authService;
    private readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    public LeaderboardService(AuthService authService)
    {
        _authService = authService;
    }

    public async Task<List<LeaderboardEntry>> GetGlobalLeaderboardAsync(string period = "alltime", int limit = 100)
    {
        var client = _authService.GetAuthorizedClient();
        var response = await client.GetAsync($"/api/leaderboard/global?period={period}&limit={limit}");
        if (!response.IsSuccessStatusCode) return new();
        var result = await response.Content.ReadFromJsonAsync<LeaderboardResponse>(_jsonOptions);
        return result?.Entries ?? new();
    }

    public async Task<List<LeaderboardEntry>> GetServerLeaderboardAsync(string region, string period = "alltime", int limit = 50)
    {
        var client = _authService.GetAuthorizedClient();
        var response = await client.GetAsync($"/api/leaderboard/server/{Uri.EscapeDataString(region)}?period={period}&limit={limit}");
        if (!response.IsSuccessStatusCode) return new();
        var result = await response.Content.ReadFromJsonAsync<LeaderboardResponse>(_jsonOptions);
        return result?.Entries ?? new();
    }

    public async Task<MyRankResponse?> GetMyRankAsync(string period = "alltime")
    {
        var client = _authService.GetAuthorizedClient();
        var response = await client.GetAsync($"/api/leaderboard/me?period={period}");
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadFromJsonAsync<MyRankResponse>(_jsonOptions);
    }
}
