# Stormfall 发布 Bilibili TOY 可行性核查

核查日期：2026-11-07。对象：`D:/Unity/project/Stormfall`，以及现有 Windows 成品 `D:/Game/Stormfall`。

## 结论

Unity 是 TOY 官方支持的技术路线，Stormfall 有制作网页衍生版的基础；当前版本不能直接上传发布，也没有足够证据确认全量移植后能在 TOY 中正常运行。现阶段应视为“可评估移植，未达到发布条件”。

优先处理素材授权和最小 WebGL 样机，再决定是否投入完整移植。建议复用射击与小地图玩法，做独立轻量版本；不建议把当前百人大地图整包作为第一版 TOY。

## 平台要求与项目证据

| 项目 | 核查结果 | 影响 |
| --- | --- | --- |
| 引擎 | Unity 6000.3.15f1；官方 FAQ 明确支持 Unity | 引擎本身不构成禁止发布的理由 |
| 构建产物 | `Assets/Editor/StormBuild.cs` 仅构建 `StandaloneWindows64`，使用 Mono 和 D3D11 | EXE/DLL 不能作为网页项目上传，需要重新构建 WebGL |
| 构建环境 | 当前指定编辑器的 `Editor/Data/PlaybackEngines/WebGLSupport` 不存在 | 本次无法执行真实 WebGL 构建；没有安装模块或更改目标平台 |
| 包体 | Windows 成品 1,371,451,037 字节，约 1.37 GB / 1308 MiB；其中 `resources.assets.resS` 约 1088 MiB | TOY 默认上传 ZIP 上限 50 MB，大配额可申请；这是严重体积风险，但 Windows 安装体积不能当作 WebGL ZIP 体积 |
| 源资源 | Assets 非 meta 文件约 1519 MiB；Resources 非 meta 文件约 124 MiB | 仅删除菜单入口不会剔除仍在 Resources 中的资产及其依赖；仍需通过 WebGL BuildReport 核算 |
| 内容规模 | 8000 米地图边长，经典模式 100 名参与者，40 种武器；团战模式 5v5 | 全量版本的启动、CPU、内存、操作复杂度不适合直接照搬到轻量入口 |
| 启动流程 | `MenuStartup.cs:42` 加载 VisualLibrary，随后 `world.GenerateSteps()`；`MenuMapLoader.cs:45` 默认开启交互模式地图预热 | 即便玩家只想玩团战，现有初始化仍有大地图负担；必须拆分启动路径 |
| 输入 | `PlayerAgent.cs:148` 起依赖鼠标、键盘；源码扫描未发现触摸 API | 电脑端需验证指针锁定、Esc、全屏；手机端需新增摇杆、镜头、开火等控制 |
| 字体 | `StormUITheme.cs:16` 和昵称输入依赖 Windows 系统字体；Assets 未发现 TTF/OTF/WOFF | 网页不能依赖玩家机器提供微软雅黑；需要随包提供有合法授权的中文字库并测试显示 |
| 昵称 | `StormHUDPresentation.cs:28` 的 `GUI.TextField` 可自由设置昵称 | 官方 FAQ 明确不允许用户自建昵称；改为 B 站 SDK 用户信息或系统预置/生成昵称 |
| 图形 | HDR 半浮点 RenderTexture、TAA、Bloom、体积 AO，原生流程设置 GPUBatched 网格变形 | 需要浏览器兼容性与低画质路径；不能用独显 Windows 帧率证明网页性能 |
| 原生/网络依赖 | 正常玩法脚本扫描未发现 P/Invoke、HTTP/WebSocket 客户端；未发现 Assets 原生 DLL 插件 | 没发现明显必须连接自建服务器的障碍；扫描不等于所有嵌入包都已通过 WebGL 兼容性验证 |

`ProjectSettings.asset:665` 中 `webGLCompressionFormat: 1`、`:669` 中 `webGLDecompressionFallback: 0`。后续需明确设置并验证 TOY 的资源部署方式。官方 FAQ 特别指出 Unity 默认压缩可能导致黑屏，建议尝试关闭压缩。本次不把序列化枚举值擅自解释为已验证可用的部署方案。

后处理包的 `AmbientOcclusion.IsEnabledAndSupported` 会检查计算着色器与 Web 平台能力。不能将使用 MultiScale AO 简化成“整个游戏一定无法运行”；更可能需要降级或该效果被跳过，最终必须实测。

## 角色素材授权：公开发布前的关键问题

实际运行角色表 `Assets/Scripts/CharacterRoster.cs:7` 包含胡桃、芭芭拉、雷电将军、神里绫华、宵宫、甘雨、八重神子、刻晴、绮良良、莱依拉、芙宁娜、娜维娅、妮露、申鹤、珊瑚宫心海，共 15 名原神角色。

已读取多份随模型保存的 `Assets/ThirdParty/PmxCharacters/*/original-terms.txt`，包括刻晴、绫华、芭芭拉等，其条文包含：

> 请勿二次配布，以及拆取部件以用于改造其他模型
>
> 请勿用于商业用途

`Assets/ThirdParty/GithubCharacters/README.md` 也将导入目的记录为本地学习，并明确 GitHub 公开不改变原模型权利及条款。该目录的动作来源也需一并核对许可。历史 CC0 角色说明不能代替当前角色的许可。

这些条文不足以证明已经获得网页游戏公开分发及平台运营所需授权。模型打包进游戏时是否符合“二次配布”的限制，需要权利方许可或明确政策支持；不能仅凭免费、同人、注明来源推定许可，也不能仅因涨粉目的就断言属于商业使用。

可选解决路径：取得覆盖具体使用方式的授权；或替换为自有/授权清楚的模型、纹理与动作，并清理构建中仍被引用的旧资源。环境资源的 Poly Haven CC0 来源已有说明，但它不覆盖角色及其他第三方内容。

## 建议的第一版 TOY 范围

1. 单独的轻量启动入口，直接进入一张小地图，不生成经典地图、不预热另外三张地图。
2. 先用一个有发布授权的角色、一张地图、少量武器，复用现有射击、受击、AI 和结算代码。
3. 优先试做 60–120 秒的靶场/生存挑战，或缩短后的团战；这是产品建议，不是现有功能或平台时长限制。
4. 浏览器低画质预设：限制分辨率、简化后处理、缩减贴图与角色细节，按实测逐步增加 AI 数量。
5. 修正字体、昵称、鼠标锁定和移动端输入后，再考虑排行榜与 B 站账号关联。

要解决体积，需要移走不需要的 Resources 资产及相关引用、检查贴图导入设置和模型细节；仅把百人改成十人主要减少运行负担，不会自动把下载包缩到 50 MB。

## 验证状态与下一道门槛

本次完成静态源码与磁盘产物审计。机器证据：`Validation/ToyAudit/2026-11-07/static-evidence.json`。

实际执行输出：

```text
STATIC_AUDIT_EVIDENCE_PASS checks=13
WEBGL_BUILD_NOT_RUN configured_editor_module_missing=true
runtime_scan={"touch_api": [], "network_client": [], "native_import": [], "webgl_conditional": []}
native_build_bytes=1371451037
```

这 13 项通过只表示审计记录与源码观察一致，不表示游戏 WebGL 编译或运行通过。现存 `Validation/build.txt` 记录 `STORM_BUILD_PASS errors=0 warnings=0 bytes=1371437645`，是已有 Windows 构建记录，本次没有重新执行，不能作为网页验证。

未验证：Unity WebGL 编译、实际 ZIP 大小、WebGL shader/IL2CPP/UniVRM 兼容性、浏览器启动时间与峰值内存、手机帧率、TOY 容器加载及账号具体配额。没有修改玩法代码、项目设置或既有构建产物，没有上传发布。

进入发布判断前需完成：安装对应 Unity WebGL 模块 → 对独立轻量版本生成 WebGL BuildReport → 检查 ZIP 根目录 index.html、入口大小及部署文件格式 → 浏览器与 TOY 容器实测 → 确认素材许可与昵称等规范。

## 官方依据

- [TOY 官方 FAQ](https://www.bilibili.com/opus/1241171666570051585)：Unity 支持、默认 50 MB 上传包、index.html 上限 1 MB、压缩黑屏、版权、昵称及设备适配。
- [TOY 发布协议](https://www.bilibili.com/toy/publish/agreement)：第五条第二项要求对模型等全部素材具有合法权利或充分授权。未登录页面会跳转，已核查的条文来自官方发布前端公开脚本。
- 同日规则与协议原始留存位于旧 TOY 项目的 `research/2026-11-07/newtoy-faq-readable.txt` 与 `newtoy-agreement-excerpts.json`；本次没有将私人项目文件上传至外部服务。
