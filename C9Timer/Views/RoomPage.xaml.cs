using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Text;
using Windows.ApplicationModel.DataTransfer;
using C9Timer.Models;

namespace C9Timer.Views;

public sealed partial class RoomPage : Page
{
    private string _activeTab = "Members";

    public RoomPage()
    {
        this.InitializeComponent();

        var vm = App.RoomViewModel;
        vm.PropertyChanged += (s, e) =>
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                if (e.PropertyName == nameof(vm.IsInRoom))
                    UpdateRoomUI();
                if (e.PropertyName == nameof(vm.ErrorMessage) && !string.IsNullOrEmpty(vm.ErrorMessage))
                    ShowError(vm.ErrorMessage);
                if (e.PropertyName == nameof(vm.RoomName))
                    RoomNameText.Text = vm.RoomName;
                if (e.PropertyName == nameof(vm.Members))
                {
                    UpdateMemberCount();
                    UpdateMyRole();
                }
                if (e.PropertyName == nameof(vm.MyRooms))
                    UpdateRoomListBar();
            });
        };

        UpdateRoomUI();
    }

    private void UpdateRoomUI()
    {
        var vm = App.RoomViewModel;
        if (vm.IsInRoom)
        {
            NoRoomPanel.Visibility = Visibility.Collapsed;
            InRoomPanel.Visibility = Visibility.Visible;
            RoomNameText.Text = vm.RoomName;
            RoomCodeText.Text = vm.RoomCode;
            MembersList.ItemsSource = vm.Members;
            ChatList.ItemsSource = vm.Messages;
            UpdateMemberCount();
            UpdateOwnerControls();
            UpdateMyRole();
            UpdateRoomListBar();
            SwitchTab("Members");
        }
        else
        {
            NoRoomPanel.Visibility = Visibility.Visible;
            InRoomPanel.Visibility = Visibility.Collapsed;
        }
    }

    private void UpdateRoomListBar()
    {
        var vm = App.RoomViewModel;
        if (vm.MyRooms.Count <= 1)
        {
            RoomListBar.Visibility = Visibility.Collapsed;
            return;
        }

        RoomListBar.Visibility = Visibility.Visible;
        RoomListPanel.Children.Clear();

        foreach (var room in vm.MyRooms)
        {
            var btn = new Button
            {
                Content = $"{room.Name} ({room.MemberCount}人)",
                FontSize = 12,
                Padding = new Thickness(10, 4, 10, 4),
                MinHeight = 0,
                Tag = room.RoomId,
                FontWeight = room.IsActive ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
                Background = room.IsActive
                    ? (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AccentFillColorDefaultBrush"]
                    : new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new Thickness(room.IsActive ? 0 : 1),
            };
            btn.Click += async (s, e) =>
            {
                if (s is Button b && b.Tag is string roomId)
                    await App.RoomViewModel.SwitchRoomCommand.ExecuteAsync(roomId);
            };
            RoomListPanel.Children.Add(btn);
        }

        var addBtn = new Button
        {
            Content = "+",
            FontSize = 12,
            Padding = new Thickness(8, 4, 8, 4),
            MinHeight = 0,
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };
        ToolTipService.SetToolTip(addBtn, "创建/加入新房间");
        addBtn.Click += JoinRoom_Click;
        RoomListPanel.Children.Add(addBtn);
    }

    private void UpdateMemberCount()
    {
        var vm = App.RoomViewModel;
        var online = vm.Members.Count(m => m.IsOnline);
        MemberCountText.Text = $"{online}/{vm.Members.Count}";
    }

    private void UpdateOwnerControls()
    {
        var isOwner = App.RoomViewModel.IsOwner;
        SettingsButton.Visibility = isOwner ? Visibility.Visible : Visibility.Collapsed;
        CloseRoomButton.Visibility = isOwner ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateMyRole()
    {
        var vm = App.RoomViewModel;
        var isAdmin = vm.IsAdmin;

        MyRoleText.Text = vm.MyRole switch
        {
            "owner" => "房主",
            "admin" => "管理员",
            "viewer" => "观察者",
            _ => "",
        };

        TabInvites.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
        TabLogs.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
    }

    // ── Tab switching ──

    private void Tab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tab)
        {
            SwitchTab(tab);
        }
    }

    private void SwitchTab(string tab)
    {
        _activeTab = tab;

        MembersPanel.Visibility = tab == "Members" ? Visibility.Visible : Visibility.Collapsed;
        ChatPanel.Visibility = tab == "Chat" ? Visibility.Visible : Visibility.Collapsed;
        InvitesPanel.Visibility = tab == "Invites" ? Visibility.Visible : Visibility.Collapsed;
        LogsPanel.Visibility = tab == "Logs" ? Visibility.Visible : Visibility.Collapsed;

        TabMembers.FontWeight = tab == "Members" ? FontWeights.SemiBold : FontWeights.Normal;
        TabChat.FontWeight = tab == "Chat" ? FontWeights.SemiBold : FontWeights.Normal;
        TabInvites.FontWeight = tab == "Invites" ? FontWeights.SemiBold : FontWeights.Normal;
        TabLogs.FontWeight = tab == "Logs" ? FontWeights.SemiBold : FontWeights.Normal;

        if (tab == "Invites") LoadInvites();
        if (tab == "Logs") LoadLogs();
    }

    // ── Member actions (context menu) ──

    private async void MemberAction_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string targetUserId) return;

        var vm = App.RoomViewModel;
        var me = App.AuthService.CurrentUser;
        if (me == null || targetUserId == me.Id) return;

        var target = vm.Members.FirstOrDefault(m => m.UserId == targetUserId);
        if (target == null) return;

        var menu = new MenuFlyout();

        if (vm.IsOwner)
        {
            var roleMenu = new MenuFlyoutSubItem { Text = "设置角色" };
            foreach (var role in new[] { ("admin", "管理员"), ("member", "成员"), ("viewer", "观察者") })
            {
                var item = new MenuFlyoutItem { Text = role.Item2, Tag = role.Item1 };
                if (target.Role == role.Item1) item.Icon = new FontIcon { Glyph = "" };
                item.Click += async (s, args) =>
                {
                    await App.RoomService.SetMemberRoleAsync(targetUserId, role.Item1);
                };
                roleMenu.Items.Add(item);
            }
            menu.Items.Add(roleMenu);

            var transferItem = new MenuFlyoutItem
            {
                Text = "转让房主",
                Icon = new FontIcon { Glyph = "" },
            };
            transferItem.Click += async (s, args) =>
            {
                var dialog = new ContentDialog
                {
                    Title = "转让房主",
                    Content = $"确定将房主转让给 {target.Username}？你将变为管理员。",
                    PrimaryButtonText = "确认",
                    CloseButtonText = "取消",
                    XamlRoot = this.XamlRoot,
                    RequestedTheme = App.CurrentTheme,
                };
                if (await dialog.ShowAsync() == ContentDialogResult.Primary)
                    await App.RoomViewModel.TransferOwnershipCommand.ExecuteAsync(targetUserId);
            };
            menu.Items.Add(transferItem);
        }

        if (vm.IsAdmin)
        {
            var muteItem = new MenuFlyoutItem
            {
                Text = target.IsMuted ? "解除禁言" : "禁言",
                Icon = new FontIcon { Glyph = target.IsMuted ? "" : "" },
            };
            muteItem.Click += async (s, args) =>
            {
                await App.RoomService.MuteMemberAsync(targetUserId, !target.IsMuted);
            };
            menu.Items.Add(muteItem);

            if (target.Role == "member")
            {
                var bossPermItem = new MenuFlyoutItem
                {
                    Text = "分配Boss权限",
                    Icon = new FontIcon { Glyph = "" },
                };
                bossPermItem.Click += async (s, args) => await ShowBossPermissionDialog(targetUserId, target.Username);
                menu.Items.Add(bossPermItem);
            }
        }

        if (vm.IsOwner || (vm.IsAdmin && (target.Role == "member" || target.Role == "viewer")))
        {
            menu.Items.Add(new MenuFlyoutSeparator());
            var kickItem = new MenuFlyoutItem
            {
                Text = "踢出",
                Icon = new FontIcon { Glyph = "", Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Red) },
            };
            kickItem.Click += async (s, args) =>
            {
                await App.RoomViewModel.KickMemberCommand.ExecuteAsync(targetUserId);
            };
            menu.Items.Add(kickItem);
        }

        if (menu.Items.Count > 0)
            menu.ShowAt(btn);
    }

    // ── Invites ──

    private async void LoadInvites()
    {
        var invites = await App.RoomService.GetInvitesAsync();
        InvitesList.ItemsSource = invites;
    }

    private async void CreateInvite_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            Title = "创建邀请码",
            PrimaryButtonText = "创建",
            CloseButtonText = "取消",
            XamlRoot = this.XamlRoot,
            RequestedTheme = App.CurrentTheme,
        };

        var panel = new StackPanel { Spacing = 12, MinWidth = 300 };
        var roleCombo = new ComboBox { Header = "默认角色", SelectedIndex = 0 };
        roleCombo.Items.Add("成员");
        roleCombo.Items.Add("观察者");
        var maxUsesBox = new NumberBox { Header = "最大使用次数 (0=不限)", Value = 0, Minimum = 0 };
        var expiresBox = new NumberBox { Header = "过期时间 (小时, 0=永不过期)", Value = 0, Minimum = 0 };
        panel.Children.Add(roleCombo);
        panel.Children.Add(maxUsesBox);
        panel.Children.Add(expiresBox);
        dialog.Content = panel;

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            var role = roleCombo.SelectedIndex == 0 ? "member" : "viewer";
            var maxUses = (int)maxUsesBox.Value;
            var expires = (int)expiresBox.Value;
            await App.RoomService.CreateInviteAsync(role, maxUses > 0 ? maxUses : null, expires > 0 ? expires : null);
            LoadInvites();
        }
    }

    private void CopyInviteCode_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string code)
        {
            var package = new DataPackage();
            package.SetText(code);
            Clipboard.SetContent(package);
        }
    }

    private async void DeleteInvite_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string inviteId)
        {
            await App.RoomService.DeleteInviteAsync(inviteId);
            LoadInvites();
        }
    }

    // ── Activity Logs ──

    private async void LoadLogs()
    {
        var logs = await App.RoomService.GetActivityLogsAsync();
        LogsList.ItemsSource = logs;
    }

    // ── Room actions (same as before) ──

    private async void CreateRoom_Click(object sender, RoutedEventArgs e)
    {
        if (!App.AuthService.IsLoggedIn)
        {
            ShowError("请先登录");
            return;
        }

        var dialog = new ContentDialog
        {
            Title = "创建房间",
            PrimaryButtonText = "创建",
            CloseButtonText = "取消",
            XamlRoot = this.XamlRoot,
            RequestedTheme = App.CurrentTheme,
        };

        var panel = new StackPanel { Spacing = 12, MinWidth = 300 };
        var nameBox = new TextBox { Header = "房间名称", PlaceholderText = "输入房间名称" };
        var passwordBox = new PasswordBox { Header = "密码 (可选)", PlaceholderText = "留空则无密码" };
        panel.Children.Add(nameBox);
        panel.Children.Add(passwordBox);
        dialog.Content = panel;

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            var name = nameBox.Text.Trim();
            if (string.IsNullOrEmpty(name)) name = $"{App.AuthService.CurrentUser?.Username}的房间";
            var password = string.IsNullOrEmpty(passwordBox.Password) ? null : passwordBox.Password;

            await App.RoomViewModel.CreateRoomCommand.ExecuteAsync((name, password));
        }
    }

    private async void JoinRoom_Click(object sender, RoutedEventArgs e)
    {
        if (!App.AuthService.IsLoggedIn)
        {
            ShowError("请先登录");
            return;
        }

        var vm = App.RoomViewModel;
        if (!vm.IsConnected)
        {
            await vm.ConnectCommand.ExecuteAsync(null);
            if (!vm.IsConnected) return;
        }

        var dialog = new ContentDialog
        {
            Title = "加入房间",
            CloseButtonText = "取消",
            XamlRoot = this.XamlRoot,
            RequestedTheme = App.CurrentTheme,
        };

        var panel = new StackPanel { Spacing = 12, MinWidth = 380 };
        var searchBox = new TextBox { PlaceholderText = "搜索房间名或输入房间码", MaxLength = 30 };
        var resultsList = new ListView
        {
            MaxHeight = 240,
            SelectionMode = ListViewSelectionMode.Single,
        };
        resultsList.ItemTemplate = (DataTemplate)Microsoft.UI.Xaml.Markup.XamlReader.Load(
            @"<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
                <Grid Padding='8,6' ColumnSpacing='8'>
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width='*' />
                        <ColumnDefinition Width='Auto' />
                    </Grid.ColumnDefinitions>
                    <StackPanel>
                        <StackPanel Orientation='Horizontal' Spacing='6'>
                            <TextBlock Text='{Binding Name}' FontSize='14' FontWeight='SemiBold' />
                            <FontIcon Glyph='&#xE72E;' FontSize='10' Visibility='{Binding HasPassword}'
                                      Foreground='{ThemeResource TextFillColorSecondaryBrush}' />
                        </StackPanel>
                        <TextBlock FontSize='11' Foreground='{ThemeResource TextFillColorSecondaryBrush}'>
                            <Run Text='房主: ' /><Run Text='{Binding OwnerName}' />
                            <Run Text='  |  ' />
                            <Run Text='{Binding RoomCode}' />
                        </TextBlock>
                    </StackPanel>
                    <TextBlock Grid.Column='1' VerticalAlignment='Center' FontSize='12'
                               Foreground='{ThemeResource TextFillColorSecondaryBrush}'>
                        <Run Text='{Binding MemberCount}' /><Run Text='/' /><Run Text='{Binding MaxMembers}' />
                    </TextBlock>
                </Grid>
            </DataTemplate>");

        var noResultText = new TextBlock
        {
            Text = "输入关键词搜索房间",
            FontSize = 12,
            Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Gray),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 12, 0, 0),
        };

        panel.Children.Add(searchBox);
        panel.Children.Add(noResultText);
        panel.Children.Add(resultsList);
        dialog.Content = panel;

        var debounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        debounceTimer.Tick += async (s, args) =>
        {
            debounceTimer.Stop();
            var query = searchBox.Text.Trim();
            if (query.Length < 1)
            {
                resultsList.ItemsSource = null;
                noResultText.Text = "输入关键词搜索房间";
                noResultText.Visibility = Visibility.Visible;
                return;
            }

            var results = await App.RoomService.SearchRoomsAsync(query);
            resultsList.ItemsSource = results;
            if (results.Count == 0)
            {
                noResultText.Text = "未找到匹配的房间";
                noResultText.Visibility = Visibility.Visible;
            }
            else
            {
                noResultText.Visibility = Visibility.Collapsed;
            }
        };

        searchBox.TextChanged += (s, args) =>
        {
            debounceTimer.Stop();
            debounceTimer.Start();
        };

        resultsList.DoubleTapped += (s, args) =>
        {
            if (resultsList.SelectedItem != null)
                dialog.Hide();
        };

        dialog.PrimaryButtonText = "加入";
        dialog.IsPrimaryButtonEnabled = false;
        resultsList.SelectionChanged += (s, args) =>
        {
            dialog.IsPrimaryButtonEnabled = resultsList.SelectedItem != null;
        };

        var dialogResult = await dialog.ShowAsync();
        debounceTimer.Stop();

        if (dialogResult == ContentDialogResult.Primary && resultsList.SelectedItem is RoomSearchResult selected)
        {
            string? password = null;
            if (selected.HasPassword)
            {
                var pwDialog = new ContentDialog
                {
                    Title = $"加入「{selected.Name}」",
                    PrimaryButtonText = "加入",
                    CloseButtonText = "取消",
                    XamlRoot = this.XamlRoot,
                    RequestedTheme = App.CurrentTheme,
                };
                var pwBox = new PasswordBox { PlaceholderText = "输入房间密码" };
                pwDialog.Content = pwBox;

                var pwResult = await pwDialog.ShowAsync();
                if (pwResult != ContentDialogResult.Primary) return;
                password = pwBox.Password;
            }

            await App.RoomViewModel.JoinRoomCommand.ExecuteAsync((selected.RoomCode, password));
        }
    }

    private async void LeaveRoom_Click(object sender, RoutedEventArgs e)
    {
        await App.RoomViewModel.LeaveRoomCommand.ExecuteAsync(null);
    }

    private async void CloseRoom_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            Title = "关闭房间",
            Content = "确定要关闭房间吗？所有成员将被移出。",
            PrimaryButtonText = "关闭",
            CloseButtonText = "取消",
            XamlRoot = this.XamlRoot,
            RequestedTheme = App.CurrentTheme,
        };

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            await App.RoomViewModel.CloseRoomCommand.ExecuteAsync(null);
        }
    }

    private async void RoomSettings_Click(object sender, RoutedEventArgs e)
    {
        var vm = App.RoomViewModel;
        var dialog = new ContentDialog
        {
            Title = "房间设置",
            PrimaryButtonText = "保存",
            CloseButtonText = "取消",
            XamlRoot = this.XamlRoot,
            RequestedTheme = App.CurrentTheme,
        };

        var panel = new StackPanel { Spacing = 12, MinWidth = 300 };
        var nameBox = new TextBox { Header = "房间名称", Text = vm.RoomName };
        var maxBox = new NumberBox { Header = "最大人数", Value = vm.MaxMembers, Minimum = vm.Members.Count, Maximum = 100 };
        panel.Children.Add(nameBox);
        panel.Children.Add(maxBox);
        dialog.Content = panel;

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            var name = nameBox.Text.Trim();
            var max = (int)maxBox.Value;
            await App.RoomService.UpdateRoomAsync(
                name != vm.RoomName ? name : null,
                null,
                max != vm.MaxMembers ? max : null);
        }
    }

    private async void SendMessage_Click(object sender, RoutedEventArgs e)
    {
        await SendMessageAsync();
    }

    private async void ChatInputBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == global::Windows.System.VirtualKey.Enter)
        {
            e.Handled = true;
            await SendMessageAsync();
        }
    }

    private async Task SendMessageAsync()
    {
        var text = ChatInputBox.Text.Trim();
        if (string.IsNullOrEmpty(text)) return;
        ChatInputBox.Text = string.Empty;
        await App.RoomService.SendMessageAsync(text);
    }

    private void CopyRoomCode_Click(object sender, RoutedEventArgs e)
    {
        var package = new DataPackage();
        package.SetText(App.RoomViewModel.RoomCode);
        Clipboard.SetContent(package);
    }

    private async Task ShowBossPermissionDialog(string targetUserId, string targetUsername)
    {
        var currentPerms = await App.RoomService.GetBossPermissionsAsync(targetUserId);
        var permSet = new HashSet<string>(currentPerms);

        var bosses = await App.DataService.LoadBossesAsync();
        var maps = App.BossListViewModel.Maps;
        var levels = App.BossListViewModel.Levels;

        var grouped = bosses
            .Where(b => b.IsEnabled)
            .GroupBy(b => maps.FirstOrDefault(m => m.Id == b.MapId)?.Name ?? b.MapId)
            .OrderBy(g => g.Key);

        var scrollViewer = new ScrollViewer { MaxHeight = 400 };
        var panel = new StackPanel { Spacing = 8, MinWidth = 360 };

        var allCheckBoxes = new List<(CheckBox cb, string bossId)>();

        var selectAllCb = new CheckBox { Content = "全选 / 全不选" };
        panel.Children.Add(selectAllCb);
        panel.Children.Add(new Border
        {
            BorderBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Gray),
            BorderThickness = new Thickness(0, 0.5, 0, 0),
            Margin = new Thickness(0, 4, 0, 4),
        });

        foreach (var group in grouped)
        {
            var mapExpander = new Expander
            {
                Header = group.Key,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                IsExpanded = false,
            };

            var mapPanel = new StackPanel { Spacing = 2 };
            var mapSelectAll = new CheckBox
            {
                Content = $"全选 {group.Key}",
                FontSize = 12,
                Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Gray),
            };

            var mapCbs = new List<CheckBox>();
            mapPanel.Children.Add(mapSelectAll);

            foreach (var boss in group.OrderBy(b => b.Name))
            {
                var levelName = levels.FirstOrDefault(l => l.Id == boss.LevelId)?.Name ?? "";
                var cb = new CheckBox
                {
                    Content = $"{boss.Name} ({levelName})",
                    IsChecked = permSet.Contains(boss.Id),
                    FontSize = 12,
                    Margin = new Thickness(16, 0, 0, 0),
                };
                mapCbs.Add(cb);
                allCheckBoxes.Add((cb, boss.Id));
                mapPanel.Children.Add(cb);
            }

            bool updating = false;
            mapSelectAll.Checked += (s, e) => { if (!updating) { updating = true; foreach (var c in mapCbs) c.IsChecked = true; updating = false; } };
            mapSelectAll.Unchecked += (s, e) => { if (!updating) { updating = true; foreach (var c in mapCbs) c.IsChecked = false; updating = false; } };
            foreach (var c in mapCbs)
            {
                c.Checked += (s, e) => { if (!updating && mapCbs.All(x => x.IsChecked == true)) { updating = true; mapSelectAll.IsChecked = true; updating = false; } };
                c.Unchecked += (s, e) => { if (!updating) { updating = true; mapSelectAll.IsChecked = mapCbs.Any(x => x.IsChecked == true) ? null : false; updating = false; } };
            }

            var allChecked = mapCbs.All(c => c.IsChecked == true);
            var noneChecked = mapCbs.All(c => c.IsChecked != true);
            mapSelectAll.IsChecked = allChecked ? true : noneChecked ? false : null;

            mapExpander.Content = mapPanel;
            panel.Children.Add(mapExpander);
        }

        bool selectAllUpdating = false;
        selectAllCb.Checked += (s, e) => { if (!selectAllUpdating) { selectAllUpdating = true; foreach (var (cb, _) in allCheckBoxes) cb.IsChecked = true; selectAllUpdating = false; } };
        selectAllCb.Unchecked += (s, e) => { if (!selectAllUpdating) { selectAllUpdating = true; foreach (var (cb, _) in allCheckBoxes) cb.IsChecked = false; selectAllUpdating = false; } };

        scrollViewer.Content = panel;

        var dialog = new ContentDialog
        {
            Title = $"分配Boss权限 — {targetUsername}",
            Content = scrollViewer,
            PrimaryButtonText = "保存",
            CloseButtonText = "取消",
            XamlRoot = this.XamlRoot,
            RequestedTheme = App.CurrentTheme,
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            var selectedBossIds = allCheckBoxes
                .Where(x => x.cb.IsChecked == true)
                .Select(x => x.bossId)
                .ToList();

            var (success, error) = await App.RoomService.AssignBossPermissionsAsync(targetUserId, selectedBossIds);
            if (!success) App.RoomViewModel.ErrorMessage = error ?? "分配失败";
        }
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
