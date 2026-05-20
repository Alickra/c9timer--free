using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using C9Timer.Models;
using C9Timer.Services;

namespace C9Timer.ViewModels;

public partial class RoomViewModel : ViewModelBase
{
    private readonly RoomService _roomService;
    private readonly AuthService _authService;

    [ObservableProperty]
    private bool _isInRoom;

    [ObservableProperty]
    private string _roomName = string.Empty;

    [ObservableProperty]
    private string _roomCode = string.Empty;

    [ObservableProperty]
    private string _ownerId = string.Empty;

    [ObservableProperty]
    private int _maxMembers = 20;

    [ObservableProperty]
    private bool _hasPassword;

    [ObservableProperty]
    private ObservableCollection<RoomMember> _members = new();

    [ObservableProperty]
    private ObservableCollection<RoomMessage> _messages = new();

    [ObservableProperty]
    private string _chatInput = string.Empty;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _isConnected;

    [ObservableProperty]
    private ObservableCollection<MyRoomInfo> _myRooms = new();

    public bool IsOwner => OwnerId == _authService.CurrentUser?.Id;
    public bool IsAdmin => MyRole is "owner" or "admin";
    public string MyRole => Members.FirstOrDefault(m => m.UserId == _authService.CurrentUser?.Id)?.Role ?? "member";

    public event EventHandler<BossKillEvent>? RemoteBossKilled;

    public RoomViewModel(RoomService roomService, AuthService authService)
    {
        _roomService = roomService;
        _authService = authService;

        _roomService.Connected += (s, e) => IsConnected = true;
        _roomService.Disconnected += (s, e) => IsConnected = false;

        _roomService.MemberJoined += (s, member) =>
        {
            App.GetMainWindow()?.DispatcherQueue.TryEnqueue(() =>
            {
                Members.Add(member);
            });
        };

        _roomService.MemberLeft += (s, evt) =>
        {
            App.GetMainWindow()?.DispatcherQueue.TryEnqueue(() =>
            {
                var existing = Members.FirstOrDefault(m => m.UserId == evt.UserId);
                if (existing != null) Members.Remove(existing);
            });
        };

        _roomService.MemberOnline += (s, evt) =>
        {
            App.GetMainWindow()?.DispatcherQueue.TryEnqueue(() =>
            {
                var member = Members.FirstOrDefault(m => m.UserId == evt.UserId);
                if (member != null) member.IsOnline = true;
            });
        };

        _roomService.MemberOffline += (s, evt) =>
        {
            App.GetMainWindow()?.DispatcherQueue.TryEnqueue(() =>
            {
                var member = Members.FirstOrDefault(m => m.UserId == evt.UserId);
                if (member != null) member.IsOnline = false;
            });
        };

        _roomService.OwnerChanged += (s, evt) =>
        {
            App.GetMainWindow()?.DispatcherQueue.TryEnqueue(() =>
            {
                foreach (var m in Members) m.IsOwner = m.UserId == evt.NewOwnerId;
                OwnerId = evt.NewOwnerId;
                OnPropertyChanged(nameof(IsOwner));
            });
        };

        _roomService.RoomUpdated += (s, evt) =>
        {
            App.GetMainWindow()?.DispatcherQueue.TryEnqueue(() =>
            {
                if (evt.Name != null) RoomName = evt.Name;
                if (evt.HasPassword.HasValue) HasPassword = evt.HasPassword.Value;
                if (evt.MaxMembers.HasValue) MaxMembers = evt.MaxMembers.Value;
            });
        };

        _roomService.MemberRoleChanged += (s, evt) =>
        {
            App.GetMainWindow()?.DispatcherQueue.TryEnqueue(() =>
            {
                var member = Members.FirstOrDefault(m => m.UserId == evt.UserId);
                if (member != null)
                {
                    member.Role = evt.Role;
                    member.IsOwner = evt.Role == "owner";
                }
            });
        };

        _roomService.MemberMuted += (s, evt) =>
        {
            App.GetMainWindow()?.DispatcherQueue.TryEnqueue(() =>
            {
                var member = Members.FirstOrDefault(m => m.UserId == evt.UserId);
                if (member != null) member.IsMuted = evt.Muted;
            });
        };

        _roomService.ChatHistoryLoaded += (s, history) =>
        {
            App.GetMainWindow()?.DispatcherQueue.TryEnqueue(() =>
            {
                Messages.Clear();
                foreach (var msg in history) Messages.Add(msg);
            });
        };

        _roomService.BossKilled += (s, evt) =>
        {
            if (evt.KilledBy != _authService.CurrentUser?.Id)
            {
                RemoteBossKilled?.Invoke(this, evt);
            }
        };

        _roomService.MessageReceived += (s, msg) =>
        {
            App.GetMainWindow()?.DispatcherQueue.TryEnqueue(() =>
            {
                Messages.Add(msg);
                if (Messages.Count > 200) Messages.RemoveAt(0);
            });
        };

        _roomService.RoomClosed += (s, reason) =>
        {
            App.GetMainWindow()?.DispatcherQueue.TryEnqueue(() =>
            {
                ClearRoomState();
                ErrorMessage = reason;
            });
        };

        _roomService.MemberKicked += (s, evt) =>
        {
            App.GetMainWindow()?.DispatcherQueue.TryEnqueue(() =>
            {
                if (evt.UserId == _authService.CurrentUser?.Id)
                {
                    ClearRoomState();
                    ErrorMessage = "你已被踢出房间";
                }
                else
                {
                    var existing = Members.FirstOrDefault(m => m.UserId == evt.UserId);
                    if (existing != null) Members.Remove(existing);
                }
            });
        };

        _roomService.RoomRejoined += (s, state) =>
        {
            App.GetMainWindow()?.DispatcherQueue.TryEnqueue(() =>
            {
                ApplyRoomState(state);
            });
        };

        _roomService.MyRoomsUpdated += (s, rooms) =>
        {
            App.GetMainWindow()?.DispatcherQueue.TryEnqueue(() =>
            {
                MyRooms = new ObservableCollection<MyRoomInfo>(rooms);
            });
        };
    }

    [RelayCommand]
    private async Task ConnectAsync()
    {
        if (!_authService.IsLoggedIn)
        {
            ErrorMessage = "请先登录";
            return;
        }

        IsLoading = true;
        ErrorMessage = string.Empty;
        try
        {
            await _roomService.ConnectAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"连接失败: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task CreateRoomAsync((string name, string? password) args)
    {
        if (!IsConnected)
        {
            await ConnectAsync();
            if (!IsConnected) return;
        }

        IsLoading = true;
        ErrorMessage = string.Empty;
        try
        {
            var bosses = await GetCurrentBossDataAsync();
            var (success, error, state) = await _roomService.CreateRoomAsync(args.name, bosses, args.password);
            if (success && state != null)
            {
                ApplyRoomState(state);
            }
            else
            {
                ErrorMessage = error ?? "创建房间失败";
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"创建房间失败: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task JoinRoomAsync((string code, string? password) args)
    {
        if (!IsConnected)
        {
            await ConnectAsync();
            if (!IsConnected) return;
        }

        IsLoading = true;
        ErrorMessage = string.Empty;
        try
        {
            var (success, error, state) = await _roomService.JoinRoomAsync(args.code, args.password);
            if (success && state != null)
            {
                ApplyRoomState(state);
            }
            else
            {
                ErrorMessage = error ?? "加入房间失败";
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"加入房间失败: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task LeaveRoomAsync()
    {
        await _roomService.LeaveRoomAsync();
        var rooms = await _roomService.GetUserRoomsAsync();
        MyRooms = new ObservableCollection<MyRoomInfo>(rooms);
        var active = rooms.FirstOrDefault(r => r.IsActive) ?? rooms.FirstOrDefault();
        if (active != null)
        {
            await SwitchRoomAsync(active.RoomId);
        }
        else
        {
            ClearRoomState();
        }
    }

    [RelayCommand]
    private async Task SwitchRoomAsync(string roomId)
    {
        var (success, error, state) = await _roomService.SetActiveRoomAsync(roomId);
        if (success && state != null)
        {
            ApplyRoomState(state);
        }
        else
        {
            ErrorMessage = error ?? "切换房间失败";
        }
    }

    [RelayCommand]
    private async Task CloseRoomAsync()
    {
        await _roomService.CloseRoomAsync();
        ClearRoomState();
    }

    [RelayCommand]
    private async Task SendMessageAsync()
    {
        if (string.IsNullOrWhiteSpace(ChatInput)) return;
        await _roomService.SendMessageAsync(ChatInput);
        ChatInput = string.Empty;
    }

    [RelayCommand]
    private async Task KickMemberAsync(string userId)
    {
        await _roomService.KickMemberAsync(userId);
    }

    [RelayCommand]
    private async Task TransferOwnershipAsync(string userId)
    {
        await _roomService.TransferOwnershipAsync(userId);
    }

    [RelayCommand]
    private async Task SetMemberRoleAsync((string userId, string role) args)
    {
        var (success, error) = await _roomService.SetMemberRoleAsync(args.userId, args.role);
        if (!success) ErrorMessage = error ?? "操作失败";
    }

    [RelayCommand]
    private async Task MuteMemberAsync((string userId, bool muted) args)
    {
        var (success, error) = await _roomService.MuteMemberAsync(args.userId, args.muted);
        if (!success) ErrorMessage = error ?? "操作失败";
    }

    public async Task NotifyBossKillAsync(string bossId, DateTime killTime)
    {
        if (_roomService.IsInRoom)
        {
            await _roomService.KillBossAsync(bossId, killTime);
        }
    }

    private void ApplyRoomState(RoomState state)
    {
        IsInRoom = true;
        RoomName = state.Name;
        RoomCode = state.RoomCode;
        OwnerId = state.OwnerId;
        MaxMembers = state.MaxMembers;
        HasPassword = state.HasPassword;
        Members = new ObservableCollection<RoomMember>(state.Members);
        Messages.Clear();
        OnPropertyChanged(nameof(IsOwner));
    }

    private void ClearRoomState()
    {
        IsInRoom = false;
        RoomName = string.Empty;
        RoomCode = string.Empty;
        OwnerId = string.Empty;
        Members.Clear();
        Messages.Clear();
        MyRooms.Clear();
    }

    private async Task<List<RoomBossData>> GetCurrentBossDataAsync()
    {
        var bosses = await App.DataService.LoadBossesAsync();
        var maps = App.BossListViewModel.Maps;
        var levels = App.BossListViewModel.Levels;
        return bosses.Where(b => b.IsEnabled).Select(b => new RoomBossData
        {
            BossId = b.Id,
            Name = b.Name,
            MapName = maps.FirstOrDefault(m => m.Id == b.MapId)?.Name ?? b.MapId,
            LevelName = levels.FirstOrDefault(l => l.Id == b.LevelId)?.Name ?? b.LevelId,
            RefreshInterval = b.RefreshInterval,
            LastKillTime = b.LastKillTime?.ToUniversalTime().ToString("o")
        }).ToList();
    }
}
