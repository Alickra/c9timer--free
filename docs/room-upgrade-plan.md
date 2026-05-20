# 房间系统升级方案

## 一、角色体系

| 角色 | 说明 | 人数限制 |
|------|------|----------|
| 房主 (owner) | 房间创建者，最高权限 | 1人 |
| 管理员 (admin) | 房主任命，协助管理 | 不限 |
| 成员 (member) | 普通成员，受Boss权限控制 | 不限 |
| 观察者 (viewer) | 只读，不能操作Boss也不能发消息 | 不限 |

## 二、权限矩阵

| 操作 | 房主 | 管理员 | 成员 | 观察者 |
|------|------|--------|------|--------|
| 修改房间设置（名称/密码/人数上限/描述） | ✅ | ❌ | ❌ | ❌ |
| 管理角色（设管理员/降级） | ✅ | ❌ | ❌ | ❌ |
| 转让房主 | ✅ | ❌ | ❌ | ❌ |
| 关闭房间 | ✅ | ❌ | ❌ | ❌ |
| 踢人 | ✅ 任何人 | ✅ 成员/观察者 | ❌ | ❌ |
| 分配Boss权限 | ✅ | ✅ | ❌ | ❌ |
| 同步Boss列表（增删Boss） | ✅ | ✅ | ❌ | ❌ |
| 管理邀请码 | ✅ | ✅ | ❌ | ❌ |
| 禁言 | ✅ | ✅ 成员/观察者 | ❌ | ❌ |
| 审批加入申请 | ✅ | ✅ | ❌ | ❌ |
| 击杀/重置Boss | ✅ 全部 | ✅ 全部 | **已分配的Boss** | ❌ |
| 发消息 | ✅ | ✅ | ✅（未禁言） | ❌ |
| 查看Boss状态 | ✅ | ✅ | ✅ | ✅ |
| 查看聊天 | ✅ | ✅ | ✅ | ✅ |

## 三、Boss权限分配

存储粒度：Boss级别。UI提供按地图/等级段批量勾选的快捷操作。

```sql
CREATE TABLE room_member_bosses (
  room_id     TEXT NOT NULL,
  user_id     TEXT NOT NULL,
  boss_id     TEXT NOT NULL,
  assigned_by TEXT,
  assigned_at TEXT NOT NULL,
  PRIMARY KEY (room_id, user_id, boss_id)
);
```

校验逻辑：
- owner / admin → 不受限，操作任意Boss
- member → 检查 room_member_bosses 表，有记录才允许
- viewer → 一律拒绝

UI分配面板：树形勾选，地图/等级段为分组节点（支持全选/半选联动）。

## 四、房间持久化

| 项目 | 旧设计 | 新设计 |
|------|--------|--------|
| 生命周期 | 所有人离开=销毁 | 持久存在，直到房主主动关闭 |
| 多房间 | 1人只能在1个房间 | 1人可加入多个房间，切换活跃房间 |
| 重连 | 自动重连当前房间 | 自动恢复上次活跃的房间 |
| 成员离线 | 从成员列表移除 | 保留在列表，标记离线状态 |

## 五、邀请系统

```sql
CREATE TABLE room_invites (
  id           TEXT PRIMARY KEY,
  room_id      TEXT NOT NULL,
  invite_code  TEXT NOT NULL UNIQUE,  -- 8位邀请码
  created_by   TEXT NOT NULL,
  default_role TEXT NOT NULL DEFAULT 'member',  -- 通过此邀请加入的默认角色
  max_uses     INTEGER,               -- NULL=不限
  use_count    INTEGER DEFAULT 0,
  expires_at   TEXT,                   -- NULL=永不过期
  created_at   TEXT NOT NULL
);
```

邀请码绑定默认角色：房主可创建"观察者专用邀请码"和"成员邀请码"。

## 六、聊天系统

```sql
CREATE TABLE room_messages (
  id         TEXT PRIMARY KEY,
  room_id    TEXT NOT NULL,
  user_id    TEXT NOT NULL,
  username   TEXT NOT NULL,
  type       TEXT NOT NULL DEFAULT 'text',  -- 'text' | 'system' | 'kill'
  text       TEXT NOT NULL,
  created_at TEXT NOT NULL
);
```

消息类型：
- text — 普通聊天
- system — 系统消息（加入/离开、角色变更、权限变更等，自动生成）
- kill — 击杀播报（"张三 击杀了 十万年雪域 - Boss名"，自动生成）

规则：500字/条，1秒1条，观察者和禁言者不能发text。进房间加载最近50条历史。

## 七、活动日志

```sql
CREATE TABLE room_activity_logs (
  id         TEXT PRIMARY KEY,
  room_id    TEXT NOT NULL,
  user_id    TEXT,
  action     TEXT NOT NULL,
  target_id  TEXT,
  detail     TEXT,  -- JSON
  created_at TEXT NOT NULL
);
```

记录的动作：member_join, member_leave, member_kick, role_change, boss_assign, boss_kill, boss_reset, room_update, invite_create

## 八、房间发现（第三期）

```sql
ALTER TABLE rooms ADD COLUMN visibility TEXT DEFAULT 'private';

CREATE TABLE room_tags (
  id       TEXT PRIMARY KEY,
  name     TEXT NOT NULL UNIQUE,
  category TEXT NOT NULL  -- 'map' | 'level' | 'play_style'
);

CREATE TABLE room_tag_map (
  room_id TEXT NOT NULL,
  tag_id  TEXT NOT NULL,
  PRIMARY KEY (room_id, tag_id)
);

CREATE TABLE room_join_requests (
  id          TEXT PRIMARY KEY,
  room_id     TEXT NOT NULL,
  user_id     TEXT NOT NULL,
  message     TEXT DEFAULT '',
  status      TEXT DEFAULT 'pending',  -- 'pending' | 'approved' | 'rejected'
  reviewed_by TEXT,
  created_at  TEXT NOT NULL,
  reviewed_at TEXT
);
```

## 九、UI布局重构

房间升级为独立顶级页面，和BOSS、排行榜、论坛平级。

```
┌──────────────────────────────────────────────────┐
│ 标题栏                                            │
├─────┬────────────────────────────────────────────┤
│     │ 房间页面（整个内容区）                         │
│ 导航 │ ┌─房间顶栏──────────────────────────────┐   │
│ 栏   │ │ 房间名 | 房间码 | 在线人数 | ⚙设置     │   │
│     │ ├─────────────────────┬──────────────────┤   │
│BOSS │ │                     │                  │   │
│房间  │ │   Boss计时器区域     │   侧栏（Tab切换） │   │
│排行  │ │  （复用Boss卡片组件   │   · 成员列表      │   │
│论坛  │ │   受权限控制）       │   · 聊天          │   │
│统计  │ │                     │   · 权限管理      │   │
│     │ │                     │   · 活动日志      │   │
│     │ │                     │   · 邀请管理      │   │
│     │ └─────────────────────┴──────────────────┘   │
└─────┴────────────────────────────────────────────┘
```

未加入房间时：显示"我的房间列表" + "创建/加入"。
原BossListPage的房间侧边栏移除，Boss页面只管本地计时。

## 十、已知Bug（第一期先修）

1. RoomState反序列化不匹配 — 服务端扁平对象 vs 客户端嵌套模型
2. memberKicked反序列化错误 — 对象当string读
3. memberOnline/memberOffline/ownerChanged 事件未注册
4. UI缺失 — 踢人按钮、关闭房间按钮、在线状态指示器

## 十一、DB变更汇总

### 第一期：无DB变更

### 第二期：
```sql
ALTER TABLE room_members ADD COLUMN role TEXT NOT NULL DEFAULT 'member'
  CHECK(role IN ('owner','admin','member','viewer'));
ALTER TABLE room_members ADD COLUMN is_muted INTEGER NOT NULL DEFAULT 0;
ALTER TABLE rooms ADD COLUMN description TEXT DEFAULT '';
ALTER TABLE rooms ADD COLUMN is_persistent INTEGER NOT NULL DEFAULT 1;

CREATE TABLE room_member_bosses (...);
CREATE TABLE room_invites (...);
CREATE TABLE room_messages (...);
CREATE TABLE room_activity_logs (...);
```

### 第三期：
```sql
ALTER TABLE rooms ADD COLUMN visibility TEXT DEFAULT 'private';
ALTER TABLE rooms ADD COLUMN last_activity_at TEXT;
ALTER TABLE rooms ADD COLUMN total_boss_kills INTEGER DEFAULT 0;

CREATE TABLE room_tags (...);
CREATE TABLE room_tag_map (...);
CREATE TABLE room_join_requests (...);
```

## 十二、实施节奏

| 阶段 | 内容 | 预估 |
|------|------|------|
| 第一期 | 修4个Bug + 补全UI + updateRoom + transferOwnership + 聊天校验 + UI布局重构（房间独立页面） | 3-4天 |
| 第二期 | 角色体系 + Boss权限分配 + 持久化房间 + 多房间 + 邀请系统 + 聊天持久化 + 活动日志 | 8-10天 |
| 第三期 | 公开房间列表 + 标签 + 搜索 + 申请审批 | 5-7天 |
