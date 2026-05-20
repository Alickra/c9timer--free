using System.Text.Json;
using SocketIOClient;
using C9Timer.Models;

namespace C9Timer.Services;

public class RoomService : IDisposable
{
    private SocketIOClient.SocketIO? _socket;
    private readonly AuthService _authService;
    private readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    public event EventHandler<RoomMember>? MemberJoined;
    public event EventHandler<MemberStatusEvent>? MemberLeft;
    public event EventHandler<MemberStatusEvent>? MemberOnline;
    public event EventHandler<MemberStatusEvent>? MemberOffline;
    public event EventHandler<BossKillEvent>? BossKilled;
    public event EventHandler<List<RoomBossData>>? BossListUpdated;
    public event EventHandler<RoomMessage>? MessageReceived;
    public event EventHandler<string>? RoomClosed;
    public event EventHandler<MemberKickedEvent>? MemberKicked;
    public event EventHandler<OwnerChangedEvent>? OwnerChanged;
    public event EventHandler<RoomUpdatedEvent>? RoomUpdated;
    public event EventHandler<MemberRoleChangedEvent>? MemberRoleChanged;
    public event EventHandler<MemberMutedEvent>? MemberMuted;
    public event EventHandler<RoomState>? RoomRejoined;
    public event EventHandler<List<RoomMessage>>? ChatHistoryLoaded;
    public event EventHandler? Connected;
    public event EventHandler<string>? Disconnected;
    public event EventHandler<string>? Error;
    public event EventHandler<List<MyRoomInfo>>? MyRoomsUpdated;

    public bool IsConnected => _socket?.Connected == true;
    public bool IsInRoom { get; private set; }
    public RoomState? CurrentRoom { get; private set; }

    public RoomService(AuthService authService)
    {
        _authService = authService;
    }

    public async Task ConnectAsync()
    {
        if (_socket?.Connected == true) return;
        if (!_authService.IsLoggedIn || string.IsNullOrEmpty(_authService.Token)) return;

        var serverUrl = AuthService.ServerUrl;

        _socket = new SocketIOClient.SocketIO(serverUrl + "/room", new SocketIOOptions
        {
            Auth = new { token = _authService.Token },
            Reconnection = true,
            ReconnectionAttempts = int.MaxValue,
            ReconnectionDelay = 1000,
            ReconnectionDelayMax = 30000,
        });

        RegisterEvents();
        await _socket.ConnectAsync();
    }

    public async Task DisconnectAsync()
    {
        if (_socket != null)
        {
            await _socket.DisconnectAsync();
            _socket.Dispose();
            _socket = null;
        }
        IsInRoom = false;
        CurrentRoom = null;
    }

    public async Task<(bool success, string? error, RoomState? state)> CreateRoomAsync(
        string name, List<RoomBossData> bosses, string? password = null)
    {
        if (_socket?.Connected != true)
            return (false, "未连接到服务器", null);

        var tcs = new TaskCompletionSource<(bool, string?, RoomState?)>();

        await _socket.EmitAsync("createRoom", response =>
        {
            try
            {
                var json = response.GetValue<JsonElement>();
                var ok = json.TryGetProperty("ok", out var okProp) && okProp.GetBoolean();
                if (!ok)
                {
                    var err = json.TryGetProperty("error", out var errProp) ? errProp.GetString() : "创建失败";
                    tcs.TrySetResult((false, err, null));
                    return;
                }
                if (json.TryGetProperty("room", out var roomProp))
                {
                    var state = JsonSerializer.Deserialize<RoomState>(roomProp.GetRawText(), _jsonOptions);
                    tcs.TrySetResult((true, null, state));
                    EmitMyRooms(json);
                }
                else
                {
                    tcs.TrySetResult((false, "服务端返回格式异常", null));
                }
            }
            catch (Exception ex)
            {
                tcs.TrySetResult((false, ex.Message, null));
            }
        }, new { name, bosses, password });

        var result = await tcs.Task;
        if (result.Item1 && result.Item3 != null)
        {
            IsInRoom = true;
            CurrentRoom = result.Item3;
        }
        return result;
    }

    public async Task<(bool success, string? error, RoomState? state)> JoinRoomAsync(
        string roomCode, string? password = null)
    {
        if (_socket?.Connected != true)
            return (false, "未连接到服务器", null);

        var tcs = new TaskCompletionSource<(bool, string?, RoomState?)>();

        await _socket.EmitAsync("joinRoom", response =>
        {
            try
            {
                var json = response.GetValue<JsonElement>();
                var ok = json.TryGetProperty("ok", out var okProp) && okProp.GetBoolean();
                if (!ok)
                {
                    var err = json.TryGetProperty("error", out var errProp) ? errProp.GetString() : "加入失败";
                    tcs.TrySetResult((false, err, null));
                    return;
                }
                if (json.TryGetProperty("room", out var roomProp))
                {
                    var state = JsonSerializer.Deserialize<RoomState>(roomProp.GetRawText(), _jsonOptions);
                    tcs.TrySetResult((true, null, state));

                    if (json.TryGetProperty("history", out var historyProp))
                    {
                        var history = JsonSerializer.Deserialize<List<RoomMessage>>(historyProp.GetRawText(), _jsonOptions);
                        if (history != null) ChatHistoryLoaded?.Invoke(this, history);
                    }
                    EmitMyRooms(json);
                }
                else
                {
                    tcs.TrySetResult((false, "服务端返回格式异常", null));
                }
            }
            catch (Exception ex)
            {
                tcs.TrySetResult((false, ex.Message, null));
            }
        }, new { roomCode, password });

        var result = await tcs.Task;
        if (result.Item1 && result.Item3 != null)
        {
            IsInRoom = true;
            CurrentRoom = result.Item3;
        }
        return result;
    }

    public async Task LeaveRoomAsync()
    {
        if (_socket?.Connected != true) return;
        await _socket.EmitAsync("leaveRoom");
        IsInRoom = false;
        CurrentRoom = null;
    }

    public async Task CloseRoomAsync()
    {
        if (_socket?.Connected != true || !IsInRoom) return;
        await _socket.EmitAsync("closeRoom");
        IsInRoom = false;
        CurrentRoom = null;
    }

    public async Task KillBossAsync(string bossId, DateTime killTime)
    {
        if (_socket?.Connected != true || !IsInRoom) return;
        await _socket.EmitAsync("killBoss", new
        {
            bossId,
            killTime = killTime.ToUniversalTime().ToString("o")
        });
    }

    public async Task SyncBossListAsync(List<RoomBossData> bosses)
    {
        if (_socket?.Connected != true || !IsInRoom) return;
        await _socket.EmitAsync("syncBossList", new { bosses });
    }

    public async Task KickMemberAsync(string userId)
    {
        if (_socket?.Connected != true || !IsInRoom) return;
        await _socket.EmitAsync("kickMember", new { userId });
    }

    public async Task SendMessageAsync(string text)
    {
        if (_socket?.Connected != true || !IsInRoom) return;
        if (string.IsNullOrWhiteSpace(text) || text.Length > 500) return;
        await _socket.EmitAsync("sendMessage", new { text });
    }

    public async Task<(bool success, string? error)> UpdateRoomAsync(
        string? name = null, string? password = null, int? maxMembers = null)
    {
        if (_socket?.Connected != true || !IsInRoom)
            return (false, "未连接到服务器");

        var tcs = new TaskCompletionSource<(bool, string?)>();

        await _socket.EmitAsync("updateRoom", response =>
        {
            try
            {
                var json = response.GetValue<JsonElement>();
                var ok = json.TryGetProperty("ok", out var okProp) && okProp.GetBoolean();
                var err = json.TryGetProperty("error", out var errProp) ? errProp.GetString() : null;
                tcs.TrySetResult((ok, err));
            }
            catch (Exception ex)
            {
                tcs.TrySetResult((false, ex.Message));
            }
        }, new { name, password, maxMembers });

        return await tcs.Task;
    }

    public async Task<List<RoomSearchResult>> SearchRoomsAsync(string query)
    {
        if (_socket?.Connected != true) return new();

        var tcs = new TaskCompletionSource<List<RoomSearchResult>>();

        await _socket.EmitAsync("searchRooms", response =>
        {
            try
            {
                var json = response.GetValue<JsonElement>();
                if (json.TryGetProperty("rooms", out var roomsProp))
                {
                    var rooms = JsonSerializer.Deserialize<List<RoomSearchResult>>(roomsProp.GetRawText(), _jsonOptions);
                    tcs.TrySetResult(rooms ?? new());
                }
                else
                {
                    tcs.TrySetResult(new());
                }
            }
            catch
            {
                tcs.TrySetResult(new());
            }
        }, new { query });

        return await tcs.Task;
    }

    public async Task<(bool success, string? error)> SetMemberRoleAsync(string userId, string role)
    {
        if (_socket?.Connected != true || !IsInRoom)
            return (false, "未连接到服务器");

        var tcs = new TaskCompletionSource<(bool, string?)>();
        await _socket.EmitAsync("setMemberRole", response =>
        {
            try
            {
                var json = response.GetValue<JsonElement>();
                var ok = json.TryGetProperty("ok", out var okProp) && okProp.GetBoolean();
                var err = json.TryGetProperty("error", out var errProp) ? errProp.GetString() : null;
                tcs.TrySetResult((ok, err));
            }
            catch (Exception ex) { tcs.TrySetResult((false, ex.Message)); }
        }, new { userId, role });
        return await tcs.Task;
    }

    public async Task<(bool success, string? error)> MuteMemberAsync(string userId, bool muted)
    {
        if (_socket?.Connected != true || !IsInRoom)
            return (false, "未连接到服务器");

        var tcs = new TaskCompletionSource<(bool, string?)>();
        await _socket.EmitAsync("muteMember", response =>
        {
            try
            {
                var json = response.GetValue<JsonElement>();
                var ok = json.TryGetProperty("ok", out var okProp) && okProp.GetBoolean();
                var err = json.TryGetProperty("error", out var errProp) ? errProp.GetString() : null;
                tcs.TrySetResult((ok, err));
            }
            catch (Exception ex) { tcs.TrySetResult((false, ex.Message)); }
        }, new { userId, muted });
        return await tcs.Task;
    }

    public async Task<(bool success, string? error, RoomState? state)> JoinRoomByInviteAsync(string inviteCode)
    {
        if (_socket?.Connected != true)
            return (false, "未连接到服务器", null);

        var tcs = new TaskCompletionSource<(bool, string?, RoomState?)>();
        await _socket.EmitAsync("joinRoomByInvite", response =>
        {
            try
            {
                var json = response.GetValue<JsonElement>();
                var ok = json.TryGetProperty("ok", out var okProp) && okProp.GetBoolean();
                if (!ok)
                {
                    var err = json.TryGetProperty("error", out var errProp) ? errProp.GetString() : "加入失败";
                    tcs.TrySetResult((false, err, null));
                    return;
                }
                if (json.TryGetProperty("room", out var roomProp))
                {
                    var state = JsonSerializer.Deserialize<RoomState>(roomProp.GetRawText(), _jsonOptions);
                    tcs.TrySetResult((true, null, state));

                    if (json.TryGetProperty("history", out var historyProp))
                    {
                        var history = JsonSerializer.Deserialize<List<RoomMessage>>(historyProp.GetRawText(), _jsonOptions);
                        if (history != null) ChatHistoryLoaded?.Invoke(this, history);
                    }
                    EmitMyRooms(json);
                }
                else
                {
                    tcs.TrySetResult((false, "服务端返回格式异常", null));
                }
            }
            catch (Exception ex) { tcs.TrySetResult((false, ex.Message, null)); }
        }, new { inviteCode });

        var result = await tcs.Task;
        if (result.Item1 && result.Item3 != null)
        {
            IsInRoom = true;
            CurrentRoom = result.Item3;
        }
        return result;
    }

    public async Task<RoomInvite?> CreateInviteAsync(string defaultRole = "member", int? maxUses = null, int? expiresInHours = null)
    {
        if (_socket?.Connected != true || !IsInRoom) return null;

        var tcs = new TaskCompletionSource<RoomInvite?>();
        await _socket.EmitAsync("createInvite", response =>
        {
            try
            {
                var json = response.GetValue<JsonElement>();
                var ok = json.TryGetProperty("ok", out var okProp) && okProp.GetBoolean();
                if (ok && json.TryGetProperty("invite", out var invProp))
                {
                    tcs.TrySetResult(JsonSerializer.Deserialize<RoomInvite>(invProp.GetRawText(), _jsonOptions));
                }
                else tcs.TrySetResult(null);
            }
            catch { tcs.TrySetResult(null); }
        }, new { defaultRole, maxUses, expiresInHours });
        return await tcs.Task;
    }

    public async Task<bool> DeleteInviteAsync(string inviteId)
    {
        if (_socket?.Connected != true || !IsInRoom) return false;

        var tcs = new TaskCompletionSource<bool>();
        await _socket.EmitAsync("deleteInvite", response =>
        {
            try
            {
                var json = response.GetValue<JsonElement>();
                tcs.TrySetResult(json.TryGetProperty("ok", out var okProp) && okProp.GetBoolean());
            }
            catch { tcs.TrySetResult(false); }
        }, new { inviteId });
        return await tcs.Task;
    }

    public async Task<List<RoomInvite>> GetInvitesAsync()
    {
        if (_socket?.Connected != true || !IsInRoom) return new();

        var tcs = new TaskCompletionSource<List<RoomInvite>>();
        await _socket.EmitAsync("getInvites", response =>
        {
            try
            {
                var json = response.GetValue<JsonElement>();
                if (json.TryGetProperty("invites", out var prop))
                    tcs.TrySetResult(JsonSerializer.Deserialize<List<RoomInvite>>(prop.GetRawText(), _jsonOptions) ?? new());
                else tcs.TrySetResult(new());
            }
            catch { tcs.TrySetResult(new()); }
        });
        return await tcs.Task;
    }

    public async Task<List<RoomActivityLog>> GetActivityLogsAsync(int limit = 50, int offset = 0)
    {
        if (_socket?.Connected != true || !IsInRoom) return new();

        var tcs = new TaskCompletionSource<List<RoomActivityLog>>();
        await _socket.EmitAsync("getActivityLogs", response =>
        {
            try
            {
                var json = response.GetValue<JsonElement>();
                if (json.TryGetProperty("logs", out var prop))
                    tcs.TrySetResult(JsonSerializer.Deserialize<List<RoomActivityLog>>(prop.GetRawText(), _jsonOptions) ?? new());
                else tcs.TrySetResult(new());
            }
            catch { tcs.TrySetResult(new()); }
        }, new { limit, offset });
        return await tcs.Task;
    }

    public async Task<(bool success, string? error)> AssignBossPermissionsAsync(string userId, List<string> bossIds)
    {
        if (_socket?.Connected != true || !IsInRoom)
            return (false, "未连接到服务器");

        var tcs = new TaskCompletionSource<(bool, string?)>();
        await _socket.EmitAsync("assignBossPermissions", response =>
        {
            try
            {
                var json = response.GetValue<JsonElement>();
                var ok = json.TryGetProperty("ok", out var okProp) && okProp.GetBoolean();
                var err = json.TryGetProperty("error", out var errProp) ? errProp.GetString() : null;
                tcs.TrySetResult((ok, err));
            }
            catch (Exception ex) { tcs.TrySetResult((false, ex.Message)); }
        }, new { userId, bossIds });
        return await tcs.Task;
    }

    public async Task<List<string>> GetBossPermissionsAsync(string userId)
    {
        if (_socket?.Connected != true || !IsInRoom) return new();

        var tcs = new TaskCompletionSource<List<string>>();
        await _socket.EmitAsync("getBossPermissions", response =>
        {
            try
            {
                var json = response.GetValue<JsonElement>();
                if (json.TryGetProperty("bossIds", out var prop))
                    tcs.TrySetResult(JsonSerializer.Deserialize<List<string>>(prop.GetRawText(), _jsonOptions) ?? new());
                else tcs.TrySetResult(new());
            }
            catch { tcs.TrySetResult(new()); }
        }, new { userId });
        return await tcs.Task;
    }

    public async Task<List<MyRoomInfo>> GetUserRoomsAsync()
    {
        if (_socket?.Connected != true) return new();

        var tcs = new TaskCompletionSource<List<MyRoomInfo>>();
        await _socket.EmitAsync("getUserRooms", response =>
        {
            try
            {
                var json = response.GetValue<JsonElement>();
                if (json.TryGetProperty("rooms", out var prop))
                    tcs.TrySetResult(JsonSerializer.Deserialize<List<MyRoomInfo>>(prop.GetRawText(), _jsonOptions) ?? new());
                else tcs.TrySetResult(new());
            }
            catch { tcs.TrySetResult(new()); }
        });
        return await tcs.Task;
    }

    public async Task<(bool success, string? error, RoomState? state)> SetActiveRoomAsync(string roomId)
    {
        if (_socket?.Connected != true)
            return (false, "未连接到服务器", null);

        var tcs = new TaskCompletionSource<(bool, string?, RoomState?)>();

        await _socket.EmitAsync("setActiveRoom", response =>
        {
            try
            {
                var json = response.GetValue<JsonElement>();
                var ok = json.TryGetProperty("ok", out var okProp) && okProp.GetBoolean();
                if (!ok)
                {
                    var err = json.TryGetProperty("error", out var errProp) ? errProp.GetString() : "切换失败";
                    tcs.TrySetResult((false, err, null));
                    return;
                }
                if (json.TryGetProperty("room", out var roomProp))
                {
                    var state = JsonSerializer.Deserialize<RoomState>(roomProp.GetRawText(), _jsonOptions);
                    tcs.TrySetResult((true, null, state));

                    if (json.TryGetProperty("history", out var historyProp))
                    {
                        var history = JsonSerializer.Deserialize<List<RoomMessage>>(historyProp.GetRawText(), _jsonOptions);
                        if (history != null) ChatHistoryLoaded?.Invoke(this, history);
                    }
                }
                else
                {
                    tcs.TrySetResult((false, "服务端返回格式异常", null));
                }
            }
            catch (Exception ex) { tcs.TrySetResult((false, ex.Message, null)); }
        }, new { roomId });

        var result = await tcs.Task;
        if (result.Item1 && result.Item3 != null)
        {
            CurrentRoom = result.Item3;
        }
        return result;
    }

    public async Task<(bool success, string? error)> TransferOwnershipAsync(string targetUserId)
    {
        if (_socket?.Connected != true || !IsInRoom)
            return (false, "未连接到服务器");

        var tcs = new TaskCompletionSource<(bool, string?)>();

        await _socket.EmitAsync("transferOwnership", response =>
        {
            try
            {
                var json = response.GetValue<JsonElement>();
                var ok = json.TryGetProperty("ok", out var okProp) && okProp.GetBoolean();
                var err = json.TryGetProperty("error", out var errProp) ? errProp.GetString() : null;
                tcs.TrySetResult((ok, err));
            }
            catch (Exception ex)
            {
                tcs.TrySetResult((false, ex.Message));
            }
        }, new { targetUserId });

        return await tcs.Task;
    }

    private void RegisterEvents()
    {
        if (_socket == null) return;

        _socket.OnConnected += (s, e) =>
        {
            Connected?.Invoke(this, EventArgs.Empty);
        };

        _socket.OnDisconnected += (s, reason) =>
        {
            Disconnected?.Invoke(this, reason);
        };

        _socket.OnError += (s, err) =>
        {
            Error?.Invoke(this, err);
        };

        _socket.On("roomRejoined", response =>
        {
            var json = response.GetValue<JsonElement>();
            var state = JsonSerializer.Deserialize<RoomState>(json.GetRawText(), _jsonOptions);
            if (state != null)
            {
                IsInRoom = true;
                CurrentRoom = state;
                RoomRejoined?.Invoke(this, state);

                if (json.TryGetProperty("history", out var historyProp))
                {
                    var history = JsonSerializer.Deserialize<List<RoomMessage>>(historyProp.GetRawText(), _jsonOptions);
                    if (history != null) ChatHistoryLoaded?.Invoke(this, history);
                }
                EmitMyRooms(json);
            }
        });

        _socket.On("memberJoined", response =>
        {
            var member = response.GetValue<RoomMember>();
            if (member != null) MemberJoined?.Invoke(this, member);
        });

        _socket.On("memberLeft", response =>
        {
            var evt = response.GetValue<MemberStatusEvent>();
            if (evt != null) MemberLeft?.Invoke(this, evt);
        });

        _socket.On("memberOnline", response =>
        {
            var evt = response.GetValue<MemberStatusEvent>();
            if (evt != null) MemberOnline?.Invoke(this, evt);
        });

        _socket.On("memberOffline", response =>
        {
            var evt = response.GetValue<MemberStatusEvent>();
            if (evt != null) MemberOffline?.Invoke(this, evt);
        });

        _socket.On("ownerChanged", response =>
        {
            var evt = response.GetValue<OwnerChangedEvent>();
            if (evt != null) OwnerChanged?.Invoke(this, evt);
        });

        _socket.On("roomUpdated", response =>
        {
            var evt = response.GetValue<RoomUpdatedEvent>();
            if (evt != null) RoomUpdated?.Invoke(this, evt);
        });

        _socket.On("memberRoleChanged", response =>
        {
            var evt = response.GetValue<MemberRoleChangedEvent>();
            if (evt != null) MemberRoleChanged?.Invoke(this, evt);
        });

        _socket.On("memberMuted", response =>
        {
            var evt = response.GetValue<MemberMutedEvent>();
            if (evt != null) MemberMuted?.Invoke(this, evt);
        });

        _socket.On("bossKilled", response =>
        {
            var evt = response.GetValue<BossKillEvent>();
            if (evt != null) BossKilled?.Invoke(this, evt);
        });

        _socket.On("bossListUpdated", response =>
        {
            var bosses = response.GetValue<List<RoomBossData>>();
            if (bosses != null) BossListUpdated?.Invoke(this, bosses);
        });

        _socket.On("messageReceived", response =>
        {
            var msg = response.GetValue<RoomMessage>();
            if (msg != null) MessageReceived?.Invoke(this, msg);
        });

        _socket.On("roomClosed", response =>
        {
            var reason = response.GetValue<string>() ?? "房间已关闭";
            IsInRoom = false;
            CurrentRoom = null;
            RoomClosed?.Invoke(this, reason);
        });

        _socket.On("memberKicked", response =>
        {
            var evt = response.GetValue<MemberKickedEvent>();
            if (evt == null) return;
            if (evt.UserId == _authService.CurrentUser?.Id)
            {
                IsInRoom = false;
                CurrentRoom = null;
            }
            MemberKicked?.Invoke(this, evt);
        });
    }

    private void EmitMyRooms(JsonElement json)
    {
        if (json.TryGetProperty("myRooms", out var prop))
        {
            var rooms = JsonSerializer.Deserialize<List<MyRoomInfo>>(prop.GetRawText(), _jsonOptions);
            if (rooms != null) MyRoomsUpdated?.Invoke(this, rooms);
        }
    }

    public void Dispose()
    {
        _socket?.Dispose();
    }
}
