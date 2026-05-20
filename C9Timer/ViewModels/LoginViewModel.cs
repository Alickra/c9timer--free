using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using C9Timer.Services;

namespace C9Timer.ViewModels;

public partial class LoginViewModel : ViewModelBase
{
    private readonly AuthService _authService;

    [ObservableProperty]
    private string _username = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _isRegisterMode;

    public bool IsLoggedIn => _authService.IsLoggedIn;
    public string? CurrentUsername => _authService.CurrentUser?.Username;

    public event EventHandler? LoginSuccess;

    public LoginViewModel(AuthService authService)
    {
        _authService = authService;
        _authService.LoginStateChanged += (s, e) =>
        {
            OnPropertyChanged(nameof(IsLoggedIn));
            OnPropertyChanged(nameof(CurrentUsername));
        };
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "请输入用户名和密码";
            return;
        }

        IsLoading = true;
        ErrorMessage = string.Empty;

        try
        {
            var (success, error) = await _authService.LoginAsync(Username, Password);
            if (success)
            {
                Password = string.Empty;
                LoginSuccess?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                ErrorMessage = error ?? "登录失败";
            }
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task RegisterAsync()
    {
        if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "请输入用户名和密码";
            return;
        }

        if (Password.Length < 6)
        {
            ErrorMessage = "密码至少6位";
            return;
        }

        IsLoading = true;
        ErrorMessage = string.Empty;

        try
        {
            var (success, error, pending) = await _authService.RegisterAsync(Username, Password);
            if (success && pending)
            {
                Password = string.Empty;
                ErrorMessage = "注册成功，请等待管理员审核";
            }
            else if (!success)
            {
                ErrorMessage = error ?? "注册失败";
            }
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        await _authService.LogoutAsync();
    }

    [RelayCommand]
    private void ToggleMode()
    {
        IsRegisterMode = !IsRegisterMode;
        ErrorMessage = string.Empty;
    }
}
