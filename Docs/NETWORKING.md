# 四人联机与部署

新增独立联机入口，保留原单机、完整四张吃鸡地图、百人规模及原竞技模式。

| 房间 | 真人上限 | 规则 |
|---|---:|---|
| 1v1 | 2 | 双方各一人，沿用竞技重生与计分 |
| 2v2 | 4 | 双方各两人，沿用竞技重生与计分 |
| 双人组队吃鸡 | 4 | 顺序每两人为一队，其余座位由原 AI 补足百人 |
| 四人组队吃鸡 | 4 | 四名真人同队，其余座位由原 AI 补足百人 |

房主创建房间，朋友通过房间码或游戏好友邀请加入；全员准备且地图加载完毕后开局。对局中任何真人断线或离开会结束房间，暂不做重连及房主迁移。

## B站接口边界

官方 FAQ 明确“联机功能需开发者自建后端”：https://www.bilibili.com/opus/1241171666570051585 。TOY SDK 的 `getUserProfile` 提供授权后的展示昵称；没有公开的全站好友在线状态接口。大厅的在线列表是连接本游戏服务的玩家，好友也是本游戏好友，不等于 B站全站好友。`toyOpenId` 不作为认证凭证。

服务使用随机设备身份与随机令牌，服务端仅存令牌 SHA-256。清理浏览器存储会失去原设备身份，暂不具备账号找回。显示昵称不是身份认证，不要将本系统当作已验证的 B站 UID 登录。

## 本机与局域网

运行环境 Node.js 24。`Server` 目录运行 `npm ci` 安装固定版本依赖。

```powershell
./Tools/Start-LanLobby.ps1
```

房主在游戏联机入口填 `ws://127.0.0.1:8787/ws`；同一局域网其他电脑填 `ws://房主局域网IP:8787/ws`。本脚本不修改系统防火墙；若本机策略不允许，需自行放行所选端口的局域网连接。该服务不需要把游戏资源复制给服务器，所有客户端须使用同一版游戏。

原生输入、移动、枪械、背包和伤害由房主模拟，客户端发送输入及背包命令；世界快照频率 15 Hz，包含人机、车辆、状态及物资变化。房主模型适合朋友开黑，暂不提供专用权威服务器防作弊、匹配天梯、跨版本房间隔离。

## TOY 公网

当前没有公网服务器，因此发布包中的公网大厅默认不启用，单机可独立使用。后续部署无需把本机暴露到公网。

1. 在自己的服务器或容器平台运行 `Server/Dockerfile`，持久化挂载 `/app/data`。
2. 通过 HTTPS 反向代理对外提供 WSS `/ws`，转发至 8787 并支持 Upgrade、长连接。健康检查为 `/health`。
3. 用环境变量 `STORM_ORIGINS` 配置实际预览页及发布页的 Origin 白名单；多个值以逗号分隔。
4. 在网页包根目录 `online-config.js` 填入 `window.STORMFALL_SERVER_URL = 'wss://你的域名/ws';` 后重新打 ZIP。
5. 在 B站预览中用两个不同账号、不同网络测试昵称授权、入房、邀请和完整对局。平台尚未验证。

没有域名与部署位置时，本地联机通过也不等于 B站跨网络联机可用。

## 验证命令

```powershell
D:/DevTools/Node/node.exe --test Server/server.test.mjs
./Tools/Invoke-NetworkAcceptance.ps1 -Rule doubles
./Tools/Invoke-NetworkAcceptance.ps1 -Rule duo
./Tools/Invoke-NetworkAcceptance.ps1 -Rule squad
```

主工程对应的验收命令为 `./Tools/Invoke-NetworkAcceptance.ps1 -Rule doubles -Executable Builds/LAN/Stormfall.exe`。主工程成品 `Builds/LAN/Stormfall.exe`，TOY 原生诊断包 `Builds/Native/StormfallToy.exe`；两者均需同目录数据文件，不能只复制一个 exe。

原生验收启动四个独立游戏进程和仅监听本机的临时服务；身份不写入游戏存档。物理内存达到 80% 时终止自己启动的测试进程。日志与截图位于 `Validation/Network`，以每次实际输出为准。
