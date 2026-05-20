using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace C9Timer.Models;

public partial class RoomMember : ObservableObject
{
    [JsonPropertyName("userId")]
    public string UserId { get; set; } = string.Empty;

    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;

    [JsonPropertyName("avatarUrl")]
    public string? AvatarUrl { get; set; }

    [JsonPropertyName("role")]
    public string Role { get; set; } = "member";

    [JsonPropertyName("isOwner")]
    public bool IsOwner { get; set; }

    [JsonPropertyName("isMuted")]
    public bool IsMuted { get; set; }

    [JsonPropertyName("joinedAt")]
    public string JoinedAt { get; set; } = string.Empty;

    [ObservableProperty]
    [property: JsonIgnore]
    private bool _isOnline = true;

    [JsonIgnore]
    public string RoleDisplay => Role switch
    {
        "owner" => "房主",
        "admin" => "管理员",
        "viewer" => "观察者",
        _ => "成员",
    };
}

public class RoomState
{
    [JsonPropertyName("roomId")]
    public string RoomId { get; set; } = string.Empty;

    [JsonPropertyName("roomCode")]
    public string RoomCode { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("ownerId")]
    public string OwnerId { get; set; } = string.Empty;

    [JsonPropertyName("ownerName")]
    public string OwnerName { get; set; } = string.Empty;

    [JsonPropertyName("hasPassword")]
    public bool HasPassword { get; set; }

    [JsonPropertyName("maxMembers")]
    public int MaxMembers { get; set; } = 20;

    [JsonPropertyName("members")]
    public List<RoomMember> Members { get; set; } = new();

    [JsonPropertyName("bosses")]
    public List<RoomBossData> Bosses { get; set; } = new();

    [JsonPropertyName("createdAt")]
    public string CreatedAt { get; set; } = string.Empty;
}

public class RoomBossData
{
    [JsonPropertyName("bossId")]
    public string BossId { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("mapName")]
    public string MapName { get; set; } = string.Empty;

    [JsonPropertyName("levelName")]
    public string LevelName { get; set; } = string.Empty;

    [JsonPropertyName("refreshInterval")]
    public int RefreshInterval { get; set; }

    [JsonPropertyName("lastKillTime")]
    public string? LastKillTime { get; set; }

    [JsonPropertyName("killedBy")]
    public string? KilledBy { get; set; }
}

public class RoomMessage
{
    [JsonPropertyName("userId")]
    public string UserId { get; set; } = string.Empty;

    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; set; } = "text";

    [JsonPropertyName("text")]
    public string Text { get; set; } = string.Empty;

    [JsonPropertyName("timestamp")]
    public string Timestamp { get; set; } = string.Empty;
}

public class BossKillEvent
{
    [JsonPropertyName("bossId")]
    public string BossId { get; set; } = string.Empty;

    [JsonPropertyName("bossName")]
    public string BossName { get; set; } = string.Empty;

    [JsonPropertyName("killTime")]
    public string KillTime { get; set; } = string.Empty;

    [JsonPropertyName("killedBy")]
    public string KilledBy { get; set; } = string.Empty;

    [JsonPropertyName("killedByName")]
    public string KilledByName { get; set; } = string.Empty;
}

public class MemberKickedEvent
{
    [JsonPropertyName("userId")]
    public string UserId { get; set; } = string.Empty;

    [JsonPropertyName("kickedBy")]
    public string KickedBy { get; set; } = string.Empty;
}

public class MemberStatusEvent
{
    [JsonPropertyName("userId")]
    public string UserId { get; set; } = string.Empty;

    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;
}

public class RoomUpdatedEvent
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("hasPassword")]
    public bool? HasPassword { get; set; }

    [JsonPropertyName("maxMembers")]
    public int? MaxMembers { get; set; }
}

public class OwnerChangedEvent
{
    [JsonPropertyName("newOwnerId")]
    public string NewOwnerId { get; set; } = string.Empty;
}

public class MemberRoleChangedEvent
{
    [JsonPropertyName("userId")]
    public string UserId { get; set; } = string.Empty;

    [JsonPropertyName("role")]
    public string Role { get; set; } = string.Empty;
}

public class MemberMutedEvent
{
    [JsonPropertyName("userId")]
    public string UserId { get; set; } = string.Empty;

    [JsonPropertyName("muted")]
    public bool Muted { get; set; }
}

public class RoomInvite
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("inviteCode")]
    public string InviteCode { get; set; } = string.Empty;

    [JsonPropertyName("createdByName")]
    public string CreatedByName { get; set; } = string.Empty;

    [JsonPropertyName("defaultRole")]
    public string DefaultRole { get; set; } = "member";

    [JsonPropertyName("maxUses")]
    public int? MaxUses { get; set; }

    [JsonPropertyName("useCount")]
    public int UseCount { get; set; }

    [JsonPropertyName("expiresAt")]
    public string? ExpiresAt { get; set; }

    [JsonPropertyName("createdAt")]
    public string CreatedAt { get; set; } = string.Empty;
}

public class RoomActivityLog
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("username")]
    public string? Username { get; set; }

    [JsonPropertyName("action")]
    public string Action { get; set; } = string.Empty;

    [JsonPropertyName("detail")]
    public string? Detail { get; set; }

    [JsonPropertyName("createdAt")]
    public string CreatedAt { get; set; } = string.Empty;

    [JsonIgnore]
    public string ActionDisplay => Action switch
    {
        "room_create" => "创建房间",
        "room_update" => "修改房间设置",
        "room_close" => "关闭房间",
        "member_join" => "加入房间",
        "member_leave" => "离开房间",
        "member_kick" => "踢出成员",
        "member_mute" => "禁言成员",
        "member_unmute" => "解除禁言",
        "role_change" => "变更角色",
        "owner_transfer" => "转让房主",
        "boss_kill" => "击杀Boss",
        "boss_assign" => "分配Boss权限",
        "invite_create" => "创建邀请码",
        _ => Action,
    };
}

public class MyRoomInfo
{
    [JsonPropertyName("roomId")]
    public string RoomId { get; set; } = string.Empty;

    [JsonPropertyName("roomCode")]
    public string RoomCode { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("memberCount")]
    public int MemberCount { get; set; }

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; }
}

public class RoomSearchResult
{
    [JsonPropertyName("roomCode")]
    public string RoomCode { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("ownerName")]
    public string OwnerName { get; set; } = string.Empty;

    [JsonPropertyName("memberCount")]
    public int MemberCount { get; set; }

    [JsonPropertyName("maxMembers")]
    public int MaxMembers { get; set; }

    [JsonPropertyName("hasPassword")]
    public bool HasPassword { get; set; }
}
