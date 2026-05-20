using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using C9Timer.Models;

namespace C9Timer.Services;

public class ForumService
{
    private readonly AuthService _authService;
    private readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    public ForumService(AuthService authService)
    {
        _authService = authService;
    }

    public async Task<ForumPostListResponse> GetPostsAsync(
        string? type = null, string? region = null, string? tag = null, int page = 1, int limit = 20)
    {
        var client = _authService.GetAuthorizedClient();
        var query = $"/api/forum/posts?page={page}&limit={limit}";
        if (!string.IsNullOrEmpty(type)) query += $"&type={Uri.EscapeDataString(type)}";
        if (!string.IsNullOrEmpty(region)) query += $"&region={Uri.EscapeDataString(region)}";
        if (!string.IsNullOrEmpty(tag)) query += $"&tag={Uri.EscapeDataString(tag)}";

        var response = await client.GetAsync(query);
        if (!response.IsSuccessStatusCode) return new();
        return await response.Content.ReadFromJsonAsync<ForumPostListResponse>(_jsonOptions) ?? new();
    }

    public async Task<ForumPostDetail?> GetPostDetailAsync(string postId)
    {
        var client = _authService.GetAuthorizedClient();
        var response = await client.GetAsync($"/api/forum/posts/{postId}");
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadFromJsonAsync<ForumPostDetail>(_jsonOptions);
    }

    public async Task<(bool success, string? error, string? postId)> CreatePostAsync(CreatePostRequest request)
    {
        var client = _authService.GetAuthorizedClient();
        var response = await client.PostAsJsonAsync("/api/forum/posts", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadFromJsonAsync<ApiError>(_jsonOptions);
            return (false, err?.Error ?? "发帖失败", null);
        }
        var result = await response.Content.ReadFromJsonAsync<JsonElement>(_jsonOptions);
        var id = result.GetProperty("id").GetString();
        return (true, null, id);
    }

    public async Task<(bool success, string? error)> AddReplyAsync(string postId, string content)
    {
        var client = _authService.GetAuthorizedClient();
        var response = await client.PostAsJsonAsync($"/api/forum/posts/{postId}/replies", new { content });
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadFromJsonAsync<ApiError>(_jsonOptions);
            return (false, err?.Error ?? "回复失败");
        }
        return (true, null);
    }

    public async Task<(bool success, string? error)> UpdatePostStatusAsync(string postId, string status)
    {
        var client = _authService.GetAuthorizedClient();
        var response = await client.PatchAsJsonAsync($"/api/forum/posts/{postId}/status", new { status });
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadFromJsonAsync<ApiError>(_jsonOptions);
            return (false, err?.Error ?? "更新状态失败");
        }
        return (true, null);
    }

    public async Task<(bool success, string? error)> DeletePostAsync(string postId)
    {
        var client = _authService.GetAuthorizedClient();
        var response = await client.DeleteAsync($"/api/forum/posts/{postId}");
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadFromJsonAsync<ApiError>(_jsonOptions);
            return (false, err?.Error ?? "删除失败");
        }
        return (true, null);
    }

    public async Task<string?> UploadImageAsync(string filePath)
    {
        var client = _authService.GetAuthorizedClient();
        using var content = new MultipartFormDataContent();
        var fileBytes = await File.ReadAllBytesAsync(filePath);
        var fileContent = new ByteArrayContent(fileBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(
            Path.GetExtension(filePath).ToLower() switch
            {
                ".png" => "image/png",
                ".gif" => "image/gif",
                ".webp" => "image/webp",
                _ => "image/jpeg"
            });
        content.Add(fileContent, "image", Path.GetFileName(filePath));

        var response = await client.PostAsync("/api/forum/upload", content);
        if (!response.IsSuccessStatusCode) return null;
        var result = await response.Content.ReadFromJsonAsync<JsonElement>(_jsonOptions);
        return result.GetProperty("url").GetString();
    }

    public async Task<List<ServerRegion>> GetRegionsAsync()
    {
        var client = _authService.GetAuthorizedClient();
        var response = await client.GetAsync("/api/forum/regions");
        if (!response.IsSuccessStatusCode) return new();
        return await response.Content.ReadFromJsonAsync<List<ServerRegion>>(_jsonOptions) ?? new();
    }

    public async Task<List<ForumTag>> GetTagsAsync()
    {
        var client = _authService.GetAuthorizedClient();
        var response = await client.GetAsync("/api/forum/tags");
        if (!response.IsSuccessStatusCode) return new();
        return await response.Content.ReadFromJsonAsync<List<ForumTag>>(_jsonOptions) ?? new();
    }
}
