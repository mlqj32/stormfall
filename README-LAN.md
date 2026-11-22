# Stormfall 局域网联机版

2026-11-17 更新：当前主版本成品为 `D:/Game/Stormfall/Stormfall.exe`（根目录 `Play.cmd`）；旧的 `Builds/LAN` 成品已不在当前目录。原角色表、四张吃鸡地图、百人及原单机模式保留。11 月 7 日曾从 TOY 同步联机及动画代码，现已按用户要求恢复主版本原动画，联机代码保留；主版本动画不得再跟随 TOY 同步。原同步备份在 `SourceAssets/Backups/network-*`，恢复记录见 `Validation/MainAnimationRestore20261117/REPORT.md`。

## 同一局域网开黑

1. 一台电脑安装 Node.js 24，在 `Server` 中执行 `npm ci`。本机现有依赖已安装。
2. 在工程根目录执行 `./Tools/Start-LanLobby.ps1`，保持终端运行。Node 路径不同可传 `-Node`。
3. 启动整个 LAN 包，点击右上角联机入口。房主服务地址填 `ws://127.0.0.1:8787/ws`；其他电脑填 `ws://房主局域网IP:8787/ws`。
4. 连接大厅后创建 1v1、2v2、双人或四人组队吃鸡；通过房间码/列表或游戏好友邀请加入，全员准备后由房主开始。

服务不自动改防火墙。其他电脑需要拿到同版 LAN 包，原游戏文件不上传服务器。好友和在线列表仅属于本游戏。真人断线或离开会结束当前房间，暂不支持重连、房主迁移及专用服务器防作弊。

最新实际构建 `STORM_LAN_BUILD_Succeeded errors=0 warnings=0`，日志 `Logs/network-lan-build.log`。四进程 2v2 操作、开火、伤害、死亡、重生、背包和队伍结果通过，证据 `Validation/Network/doubles-20261107-155550`。最后大厅显示修正已重新编译通过。

更多架构和部署说明见 `Docs/NETWORKING.md`。TOY 网页 ZIP 在独立副本 `D:/Unity/project/StormfallToy/Builds/Toy/StormfallToy.zip`；TOY 公网大厅尚需自行部署 WSS 后端，B站不代建。

## 2026-11-07 地图预载优化

同步道路精度/深度修复及启动预载 4 张吃鸡图和 4 张竞技图；切图复用缓存，竞技开局复用静态几何。最新 `Logs/web-fixes-lan-final.log` 构建成功，`Validation/StartupMaps/results.txt` 为 22 项 PASS。改前备份 `SourceAssets/Backups/web-fixes-20261107` 与 `depth-fix-20261107`。网页版退出流程仅 TOY 使用，桌面退出正常关闭进程。
