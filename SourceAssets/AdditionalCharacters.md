# 新增常服角色

按用户确认，以服装完整的流萤、符玄补充角色；此前下载的铃、星改造版未加入运行时角色。

| 角色 | GitHub 来源 | 项目内槽位 |
| --- | --- | --- |
| 流萤 | https://github.com/stalomeow/StarRailMotionCapture/tree/main/Client/StarRailMotionCapture/Assets/Firefly | AnimeFemale_I |
| 符玄 | https://github.com/Gaolingx/HonkaiStarRailToonShader/tree/main/Samples~/TestModels/FuXuan | AnimeFemale_J |

仅下载 FBX 和所需贴图，未克隆完整仓库。逐文件来源、大小、SHA-256 记录于 `Validation/MapCycle/extra-model-manifest.json`。角色及原始美术归原权利人；仓库代码许可证不等同于角色模型许可证。

导入器 `Assets/Editor/GithubCharacterImport.cs` 的 `PrepareAdditional` 将骨架归一为 Humanoid，重定向本项目待机、走、跑动作，添加头发次级运动。当前使用项目已有角色着色器，并非原作完整着色器、光照或全套战斗动作。原模型自带武器、专用脸部阴影遮罩不作为角色表面渲染，游戏武器仍由装备系统控制。

菜单“出战角色”循环选择全部十名角色，下次开局生效；AI 也使用完整角色名单。准备资产、LOD 与验证输出位于 `Assets/ThirdParty/GithubCharacters/`、`Assets/Resources/Stormfall/CharacterLods/`、`Validation/MapCycle/Lightweight/`。
