# 联机自建与费用

本项目已经带有 Node.js WebSocket 后端，无需重新开发大厅。B站 TOY 托管网页资源，不代建本项目的联机服务器。大厅只显示连接本游戏服务的玩家。

## 免费先测

同一局域网：运行 `Tools/Start-LanLobby.ps1`，不产生云托管费用；服务电脑必须开机，仍有电费和网络成本。

跨网络：Render 免费 Web Service 可用于 2—4 人试验。平台提供 HTTPS/WSS 子域名，不必先买域名或自己配证书。它不是保证长期稳定的免费游戏专服。

2026-11-07 核查官方文档：免费服务 512 MB，每个 workspace 每月共 750 免费实例小时；15 分钟没有入站 HTTP 请求或现有 WebSocket 消息会休眠，唤醒约需一分钟。免费文件系统是临时的，休眠、重启或重新部署会丢失本地文件，且不支持持久磁盘。本项目 `Server/data/accounts.json` 存账号/好友，所以原样免费部署只能作临时测试；要保留好友需另接持久数据库，或选带持久磁盘的付费服务。浏览器留存的设备身份不等于服务器数据库备份。

当次价格页 Hobby 含 5 GB/月出站流量；游戏快照以 15 Hz 转发，不能保证免费额度足够长期开放。用尽免费实例小时会停服，流量超额规则及账户支出限制须在部署时确认，不能保证任何情况下都不扣费。付费 Starter 计算实例标价 $7/月，持久磁盘和超额流量另计。境外节点到国内 B站玩家的延迟与连通性尚未实测。

## Render 部署步骤

1. 登录自己的 Render 账户。将 **Server 子目录**放入自己的私有 Git 仓库，再新建 Web Service。不要上传整个 Unity 工程。源码上传、注册及接受服务条款需由账户所有者确认。
2. 仓库若以工程根为根，Root Directory 填 `Server`；若仅上传 Server 内容则留空。选择 Node，Build Command `npm ci --omit=dev`，Start Command `npm start`，Instance Type `Free`，Health Check `/health`。环境变量 `HOST=0.0.0.0`；端口使用平台注入的 `PORT`，现有服务已支持。
3. 设 `STORM_ORIGINS` 为实际 TOY 预览与发布页的 Origin，多个用逗号分隔（Origin 仅协议+主机+可选端口，不含路径）。部署后访问 `https://服务名.onrender.com/health`，应返回 `{"ok":true,"protocol":1}`。网页连接地址为 `wss://服务名.onrender.com/ws`。
4. 把该地址写入 `Builds/WebGL/online-config.js` 的 `window.STORMFALL_SERVER_URL`，再运行 `Tools/Build-Toy.ps1 -Action Package`。无需重编 Unity。用两台不同网络设备验收入房、准备、移动、开火、邀请与断线行为。

建议先免费验证连通与实际流量，再决定正式托管。四人房间仍由玩家房主模拟，后端转发；没有专服防作弊、断线重连或房主迁移。

官方来源：

- https://render.com/docs/free
- https://render.com/docs/websocket
- https://render.com/pricing
- https://www.bilibili.com/opus/1241171666570051585

本次未注册服务、上传源码、购买资源或部署公网地址。
