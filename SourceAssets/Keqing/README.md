# 刻晴原始模型

从 GitHub 项目 [yuri-kiss/genshin-models](https://github.com/yuri-kiss/genshin-models) 所列的官方活动下载链接取得，仅下载此模型 ZIP，未克隆完整项目。

原始包：`Validation/MapCycle/Downloads/Keqing/Keqing-official-v2.zip`。完整来源、大小和 SHA-256 见 `Validation/MapCycle/keqing-manifest.json`；结构校验见 `keqing-inspection.json`。

保留全部原始贴图与 readme。此为官方公开分发的 MMD/PMX 资源，附带原作者使用条款；并非模型采用了 GitHub 项目代码的开源许可证。

模型含骨骼、表情与物理描述，不含 VMD/FBX 动作片段。已通过 `Tools/convert_pmx_character.py` 和 `Assets/Editor/PmxCharacterImport.cs` 转换为 Humanoid，接入角色槽 H，保留胡桃、黄泉及原有角色。菜单“出战角色”可选刻晴。

运行资产位于 `Assets/ThirdParty/PmxCharacters/Keqing/Prepared/`，角色预制体为 `Assets/Resources/Stormfall/Characters/AnimeFemale_H.prefab`。已归一身高、转换材质、保留表情并添加头发次级运动；待机、行走、奔跑重定向自本项目已有动作库，不是原作完整战斗动画或完整 MMD 物理模拟。
