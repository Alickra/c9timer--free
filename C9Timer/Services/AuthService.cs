using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using C9Timer.Models;

namespace C9Timer.Services;

public class AuthService
{
    private readonly HttpClient _httpClient;
    private readonly string _authFilePath;
    private readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };
    private AuthState _state = new();

    public event EventHandler? LoginStateChanged;

    public bool IsLoggedIn => _state.User != null && !string.IsNullOrEmpty(_state.Token);
    public UserInfo? CurrentUser => _state.User;
    public string? Token => _state.Token;
    public bool RememberPassword => _state.RememberPassword;
    public string SavedUsername => _state.SavedUsername;
    public string SavedPassword => _state.SavedPassword;

    public const string ServerUrl = "http://localhost:3000";

    public AuthService()
    {
        _httpClient = new HttpClient { BaseAddress = new Uri(ServerUrl) };

        _authFilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "C9Timer", "Data", "auth.json");
    }

    public async Task InitializeAsync()
    {
        await LoadAuthStateAsync();
        if (!string.IsNullOrEmpty(_state.Token))
        {
            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _state.Token);

            try
            {
                var user = await GetMeAsync();
                if (user != null)
                {
                    _state.User = user;
                    LoginStateChanged?.Invoke(this, EventArgs.Empty);
                    return;
                }
                else
                {
                    await TryRefreshAsync();
                    if (IsLoggedIn) return;
                }
            }
            catch
            {
                await TryRefreshAsync();
                if (IsLoggedIn) return;
            }
        }

        if (_state.RememberPassword &&
            !string.IsNullOrEmpty(_state.SavedUsername) &&
            !string.IsNullOrEmpty(_state.SavedPassword))
        {
            try
            {
                var password = DecodePassword(_state.SavedPassword);
                await LoginAsync(_state.SavedUsername, password, true);
            }
            catch { }
        }
    }

    public async Task<(bool success, string? error)> LoginAsync(string username, string password, bool rememberPassword = false)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/auth/login",
                new LoginRequest { Username = username, Password = password });

            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadFromJsonAsync<ApiError>(_jsonOptions);
                return (false, err?.Error ?? "登录失败");
            }

            var result = await response.Content.ReadFromJsonAsync<AuthResponse>(_jsonOptions);
            if (result == null) return (false, "响应解析失败");

            _state.RememberPassword = rememberPassword;
            if (rememberPassword)
            {
                _state.SavedUsername = username;
                _state.SavedPassword = EncodePassword(password);
            }
            else
            {
                _state.SavedUsername = string.Empty;
                _state.SavedPassword = string.Empty;
            }

            await SetAuthStateAsync(result.Token, result.RefreshToken, result.User);
            return (true, null);
        }
        catch (HttpRequestException ex)
        {
            return (false, $"无法连接服务器: {ex.Message}");
        }
        catch (Exception ex)
        {
            return (false, $"登录异常: {ex.Message}");
        }
    }

    private static string EncodePassword(string password)
    {
        return Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(password));
    }

    private static string DecodePassword(string encoded)
    {
        return System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
    }

    public async Task<(bool success, string? error, bool pending)> RegisterAsync(string username, string password)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/auth/register",
                new LoginRequest { Username = username, Password = password });

            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadFromJsonAsync<ApiError>(_jsonOptions);
                return (false, err?.Error ?? "注册失败", false);
            }

            return (true, null, true);
        }
        catch (HttpRequestException ex)
        {
            return (false, $"无法连接服务器: {ex.Message}", false);
        }
        catch (Exception ex)
        {
            return (false, $"注册异常: {ex.Message}", false);
        }
    }

    public async Task LogoutAsync()
    {
        _state = new AuthState();
        _httpClient.DefaultRequestHeaders.Authorization = null;
        await SaveAuthStateAsync();
        LoginStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task SetRememberPasswordAsync(bool remember)
    {
        _state.RememberPassword = remember;
        if (!remember)
        {
            _state.SavedUsername = string.Empty;
            _state.SavedPassword = string.Empty;
        }
        await SaveAuthStateAsync();
    }

    public HttpClient GetAuthorizedClient()
    {
        return _httpClient;
    }

    public async Task<(bool success, string? error)> ChangePasswordAsync(string oldPassword, string newPassword)
    {
        try
        {
            var response = await _httpClient.PatchAsJsonAsync("/api/auth/password",
                new { oldPassword, newPassword });

            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadFromJsonAsync<ApiError>(_jsonOptions);
                return (false, err?.Error ?? "修改密码失败");
            }
            return (true, null);
        }
        catch (HttpRequestException ex)
        {
            return (false, $"无法连接服务器: {ex.Message}");
        }
        catch (Exception ex)
        {
            return (false, $"修改密码异常: {ex.Message}");
        }
    }

    public async Task<(bool success, string? error, string? avatarUrl)> UploadAvatarAsync(string filePath)
    {
        try
        {
            using var content = new MultipartFormDataContent();
            var fileBytes = await File.ReadAllBytesAsync(filePath);
            var fileContent = new ByteArrayContent(fileBytes);
            fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
                filePath.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg");
            content.Add(fileContent, "avatar", Path.GetFileName(filePath));

            var response = await _httpClient.PatchAsync("/api/auth/avatar", content);

            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadFromJsonAsync<ApiError>(_jsonOptions);
                return (false, err?.Error ?? "上传头像失败", null);
            }

            var result = await response.Content.ReadFromJsonAsync<JsonElement>(_jsonOptions);
            var avatarUrl = result.GetProperty("avatarUrl").GetString();

            if (_state.User != null && avatarUrl != null)
            {
                _state.User.AvatarUrl = avatarUrl;
                await SaveAuthStateAsync();
                LoginStateChanged?.Invoke(this, EventArgs.Empty);
            }

            return (true, null, avatarUrl);
        }
        catch (HttpRequestException ex)
        {
            return (false, $"无法连接服务器: {ex.Message}", null);
        }
        catch (Exception ex)
        {
            return (false, $"上传头像异常: {ex.Message}", null);
        }
    }

    private async Task<UserInfo?> GetMeAsync()
    {
        var response = await _httpClient.GetAsync("/api/auth/me");
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadFromJsonAsync<UserInfo>(_jsonOptions);
    }

    private async Task TryRefreshAsync()
    {
        if (string.IsNullOrEmpty(_state.RefreshToken))
        {
            await LogoutAsync();
            return;
        }

        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/auth/refresh",
                new RefreshRequest { RefreshToken = _state.RefreshToken });

            if (!response.IsSuccessStatusCode)
            {
                await LogoutAsync();
                return;
            }

            var result = await response.Content.ReadFromJsonAsync<RefreshResponse>(_jsonOptions);
            if (result == null)
            {
                await LogoutAsync();
                return;
            }

            _state.Token = result.Token;
            _state.RefreshToken = result.RefreshToken;
            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _state.Token);

            var user = await GetMeAsync();
            _state.User = user;
            await SaveAuthStateAsync();
            LoginStateChanged?.Invoke(this, EventArgs.Empty);
        }
        catch
        {
            await LogoutAsync();
        }
    }

    private async Task SetAuthStateAsync(string token, string refreshToken, UserInfo user)
    {
        _state.Token = token;
        _state.RefreshToken = refreshToken;
        _state.User = user;
        _httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
        await SaveAuthStateAsync();
        LoginStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task LoadAuthStateAsync()
    {
        try
        {
            if (File.Exists(_authFilePath))
            {
                var json = await File.ReadAllTextAsync(_authFilePath);
                _state = JsonSerializer.Deserialize<AuthState>(json, _jsonOptions) ?? new AuthState();
            }
        }
        catch
        {
            _state = new AuthState();
        }
    }

    private async Task SaveAuthStateAsync()
    {
        try
        {
            var dir = Path.GetDirectoryName(_authFilePath)!;
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            var json = JsonSerializer.Serialize(_state, _jsonOptions);
            await File.WriteAllTextAsync(_authFilePath, json);
        }
        catch { }
    }
}
