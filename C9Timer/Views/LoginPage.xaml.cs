using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace C9Timer.Views;

public sealed partial class LoginPage : Page
{
    private bool _isRegisterMode;

    public LoginPage()
    {
        this.InitializeComponent();
        LoadSavedCredentials();
        UpdateUI();
        App.AuthService.LoginStateChanged += (s, e) =>
        {
            DispatcherQueue.TryEnqueue(UpdateUI);
        };
    }

    private void LoadSavedCredentials()
    {
        if (App.AuthService.RememberPassword)
        {
            UsernameBox.Text = App.AuthService.SavedUsername;
            try
            {
                var encoded = App.AuthService.SavedPassword;
                if (!string.IsNullOrEmpty(encoded))
                {
                    PasswordBox.Password = System.Text.Encoding.UTF8.GetString(
                        Convert.FromBase64String(encoded));
                }
            }
            catch { }
            RememberPasswordCheckBox.IsChecked = true;
        }
    }

    private void UpdateUI()
    {
        if (App.AuthService.IsLoggedIn)
        {
            LoginPanel.Visibility = Visibility.Collapsed;
            ProfilePanel.Visibility = Visibility.Visible;
            var user = App.AuthService.CurrentUser!;
            UsernameText.Text = user.Username;
            RoleText.Text = user.Role == "admin" ? "管理员" : "玩家";
            AvatarPicture.DisplayName = user.Username;
        }
        else
        {
            LoginPanel.Visibility = Visibility.Visible;
            ProfilePanel.Visibility = Visibility.Collapsed;
        }
    }

    private async void PrimaryButton_Click(object sender, RoutedEventArgs e)
    {
        var username = UsernameBox.Text.Trim();
        var password = PasswordBox.Password;

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            ShowError("请输入用户名和密码");
            return;
        }

        SetLoading(true);
        ErrorText.Visibility = Visibility.Collapsed;

        if (_isRegisterMode)
        {
            var (success, error, pending) = await App.AuthService.RegisterAsync(username, password);
            SetLoading(false);
            if (success && pending)
            {
                ShowSuccess("注册成功，请等待管理员审核通过后再登录");
                PasswordBox.Password = string.Empty;
            }
            else if (!success)
            {
                ShowError(error ?? "注册失败");
            }
        }
        else
        {
            var remember = RememberPasswordCheckBox.IsChecked == true;
            var (success, error) = await App.AuthService.LoginAsync(username, password, remember);
            SetLoading(false);
            if (!success)
            {
                ShowError(error ?? "登录失败");
            }
            else
            {
                if (!remember) PasswordBox.Password = string.Empty;
            }
        }
    }

    private void ToggleMode_Click(object sender, RoutedEventArgs e)
    {
        _isRegisterMode = !_isRegisterMode;
        TitleText.Text = _isRegisterMode ? "注册" : "登录";
        PrimaryButton.Content = _isRegisterMode ? "注册" : "登录";
        ToggleModeLink.Content = _isRegisterMode ? "已有账号？登录" : "没有账号？注册";
        ErrorText.Visibility = Visibility.Collapsed;
    }

    private async void Logout_Click(object sender, RoutedEventArgs e)
    {
        await App.AuthService.LogoutAsync();
    }

    private async void ChangePassword_Click(object sender, RoutedEventArgs e)
    {
        var panel = new StackPanel { Spacing = 12 };
        var oldPwBox = new PasswordBox { Header = "旧密码", PlaceholderText = "输入当前密码" };
        var newPwBox = new PasswordBox { Header = "新密码", PlaceholderText = "至少6位" };
        var confirmBox = new PasswordBox { Header = "确认新密码", PlaceholderText = "再次输入新密码" };
        panel.Children.Add(oldPwBox);
        panel.Children.Add(newPwBox);
        panel.Children.Add(confirmBox);

        var dialog = new ContentDialog
        {
            Title = "修改密码",
            Content = panel,
            PrimaryButtonText = "确认修改",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = this.XamlRoot,
            RequestedTheme = App.CurrentTheme
        };

        var result = await dialog.ShowAsync();
        if (result != ContentDialogResult.Primary) return;

        if (string.IsNullOrWhiteSpace(newPwBox.Password) || newPwBox.Password.Length < 6)
        {
            ShowError("新密码至少6位");
            return;
        }
        if (newPwBox.Password != confirmBox.Password)
        {
            ShowError("两次输入的新密码不一致");
            return;
        }

        var (success, error) = await App.AuthService.ChangePasswordAsync(oldPwBox.Password, newPwBox.Password);
        if (success)
            ShowSuccess("密码修改成功");
        else
            ShowError(error ?? "修改密码失败");
    }

    private async void ChangeAvatar_Click(object sender, RoutedEventArgs e)
    {
        var picker = new global::Windows.Storage.Pickers.FileOpenPicker();
        picker.SuggestedStartLocation = global::Windows.Storage.Pickers.PickerLocationId.PicturesLibrary;
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");
        picker.FileTypeFilter.Add(".png");

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.GetMainWindow());
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

        var file = await picker.PickSingleFileAsync();
        if (file == null) return;

        var result = await App.AuthService.UploadAvatarAsync(file.Path);
        if (result.success)
        {
            ShowSuccess("头像更新成功");
            UpdateUI();
        }
        else
        {
            ShowError(result.error ?? "上传头像失败");
        }
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(
            Microsoft.UI.Colors.IndianRed);
        ErrorText.Visibility = Visibility.Visible;
    }

    private void ShowSuccess(string message)
    {
        ErrorText.Text = message;
        ErrorText.Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(
            Microsoft.UI.Colors.LimeGreen);
        ErrorText.Visibility = Visibility.Visible;
    }

    private void SetLoading(bool loading)
    {
        LoadingRing.IsActive = loading;
        LoadingRing.Visibility = loading ? Visibility.Visible : Visibility.Collapsed;
        PrimaryButton.IsEnabled = !loading;
        UsernameBox.IsEnabled = !loading;
        PasswordBox.IsEnabled = !loading;
    }
}
