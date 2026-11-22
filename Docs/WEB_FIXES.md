# 网页道路、退出与全地图预载修复

2026-11-07。保留四张原吃鸡地图、百人、原模式和地图布局。

道路有两层原因：原先 65×65 精细道路与 33×33 远景地形不匹配；WebGL 常规深度缓冲下，0.035 m 近裁剪面与 12 km 远裁剪面使贴地路面在远处深度争抢。修复为道路块保留精细地形、路面/标线使用 PBR 深度偏移 shader、菜单近裁剪面 2 m，进入对局恢复原 0.035 m。并非抬高全地形或删道路。

网页版不再调用 Application.Quit；保存设置、离开房间、返回菜单并显示结束页，可返回游戏，无需重新下载/生成地图。还修复了 canvas 独占全屏隐藏 HTML 结束页造成的假死：全屏按钮改为整个文档全屏，退出时离开现有全屏层，并处理浏览器拒绝全屏的 Promise。桌面退出仍为正常退出进程。

启动条覆盖下载/解压和真实分帧预载。四张吃鸡图加四张竞技图全部准备完后开放菜单；切图使用缓存，竞技开局共享预载网格和材质，仍创建本局人物/物资/目标。首次等待更长，不能承诺开局所有动态对象零成本。

## 本次新鲜验证

- TOY 原生构建：`Logs/web-fixes-native-final.log`，0 错误、0 构建警告。
- WebGL 构建：`Logs/web-fixes-web-final.log`，0 错误、0 构建警告。
- 主工程 LAN：`Logs/web-fixes-lan-final.log`，0 错误、0 构建警告。
- 两工程 `Validation/StartupMaps/results.txt` 均为 `STARTUP_MAPS_PASS checks=22 failures=0 errors=0`。真实启动预载 8 图、4 次吃鸡切图无额外生成、4 种竞技模式复用地图及真实 100 人雨林开局/返回通过。TOY 本次约 23.16 秒，主工程约 23.66 秒；不是网页耗时。
- 4 张图分别抽样 20896/19516/20252/71881 个路面三角中心，全部高于实际远景显示地形，最小间距约 0.0399 m。此为几何检查，另以真实浏览器截图确认深度问题修复。
- 真实浏览器操作证据：`Validation/WebFixes/browser-result.json` 及同目录图片。最终联想 Chromium 浏览器验证雨林道路连续、缓存切图、全屏退出、恢复菜单和普通窗口再次退出。网页首次约 55 秒来自此前本机内置浏览器测量；最终原生浏览器这次未计时。内置浏览器自动化曾出现焦点/坐标异常与 not-granted 提示，未计作退出恢复通过证据。
- 范围检查 `TOY_SCOPE_PASS unchanged=314 platform_or_character_changes=7 errors=0`；地图场景资源保持源工程一致。
- Unity 结构检查 `STORM_STRUCTURE_PASS files=368 blocks=9706 guids=4720 references=72008 errors=0`。
- ZIP 50,723,818 字节 / 48.37 MiB，6 文件，完整性、50 MiB 本地配额和逐文件与 WebGL 输出一致检查通过。SHA-256 `dc3fe9c99452a7ec55ff904157fe5c400462db11fd9c746c7e814ff49f4c94d9`。

改前主工程备份：`SourceAssets/Backups/web-fixes-20261107` 与 `depth-fix-20261107`。原角色表保留，网页模板/桥接只在独立 TOY 副本。

本机浏览器通过不代替 B站容器或跨网络 WSS 验收；未上传发布、未部署公网服务器。网页仍有 Unity 浏览器存档同步弃用提示、旧 PPv2 shader 不支持及 WebGL 警告，不宣称控制台完全无警告。最终 Unity 编译后只修改了 HTML 模板与生成的 index（全屏处理），JavaScript 语法检查通过；重新打包并核对 ZIP 与输出逐文件一致。免费部署见 `FREE_HOSTING.md`。
