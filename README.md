# C9Timer

**C9Timer — Boss respawn timer for Continent of the Ninth Seal (C9)**

《第九大陆》(C9) BOSS 刷新计时器：记录击杀时间、倒计时、到点提醒。

## 功能

- BOSS 刷新倒计时与状态提示（refreshed / warning / waiting）
- 读取游戏日志自动记录 BOSS 击杀（GBK 日志尾随 + 正则匹配）
- Windows Toast 通知、托盘图标、全局快捷键
- BOSS 列表筛选/分组、深色/浅色主题、房间/排行榜/论坛

## 技术栈

WinUI 3 + C# + .NET 10 + Windows App SDK（MVVM）

## 构建

```bash
# Debug
dotnet build C9Timer/C9Timer.csproj -c Debug -p:Platform=x64

# Release 自包含发布
dotnet publish C9Timer/C9Timer.csproj -c Release -r win-x64 --self-contained true -o publish/win-x64

# 安装包（Inno Setup 6 / WiX）
powershell ./build-exe.ps1
powershell ./build-msi.ps1
```

## 目录

- `C9Timer/` — WinUI 3 客户端
- `c9timer-server/` — 服务端
- `c9_boss_data/` — BOSS 数据
- `docs/` — 设计文档
- `C9Timer.Installer/`、`installer/` — 打包脚本

## 许可

[MIT](LICENSE)
