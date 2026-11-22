# 萝薇角色接入 — 2026-11-22

原始输入保存在 `Original/LuoWei_Source.fbx`，与提供的源文件 SHA-256 一致。导入时使用了提供的萝薇参考图。

## 当前交付

- 可编辑模型：`SourceAssets/LuoWei/LuoWei_Rigged.blend`。
- Unity 模型：`Assets/Art/LuoWei/LuoWei_Rigged.fbx`，4K 色图 `LuoWei_Color.png` 已局部修复左侧鬓发的源贴图污染。
- 预制体：`Assets/Resources/Stormfall/Characters/AnimeFemale_P.prefab`，角色列表第 16 位“萝薇”。
- 唯一正式构建：`D:/Game/Stormfall/Stormfall.exe`，主界面“出战角色 → 萝薇”。
- 对照图：`Validation/LuoWeiImport/FullRigCorrection/full-before-after.jpg`。
- 21 种姿态总览：`Validation/LuoWeiImport/FullRigCorrection/all-poses.jpg`。

## 当前模型与绑定

恢复原 FBX 连续的粉色披肩外套表面、白领和金边前襟，去掉此前新增的筒状披肩。肩关节从身体中心两侧各 0.145 m 收回至 0.120 m，并相应移动肘、腕位置、收窄白色内袖。披肩按原本自然下垂轮廓反解到绑定姿态，侧面平滑跟随肩臂。修正腋下原图投影带来的白色斑块，采用局部 UV 重映射，不覆盖原贴图。

双手原先仅按手的伸出方向旋转，保留了原作托物姿势的掌心翻转；右腕定位和手指骨骼归属也有偏差。当前通过袖口测量位置与手部网格测地距离识别五根手指，重新拟合关节、校正掌心完整坐标系，并把弯曲手指整理到中性绑定姿态。指部蒙皮只混合对应手指链和手掌，避免相邻手指串权重。

共 68 根骨骼，包括人形、手指、3 组长发链和 8 个裙片。每顶点最多 4 个归一化权重。LOD 三角面数为 50,961 / 25,467 / 11,204。头发沿用 VRM 弹簧碰撞，裙片沿用专属 `LuoWeiSkirtMotion`。原星形道具单独保留在 Blender 文件内并隐藏，不参与持枪手蒙皮。

`AuthoredLocomotion.cs`、`FemaleCharacterRig.cs`、`Locomotion.asset` 与修正前哈希一致；没有修改共享动作库，也没有导入 TOY 动作。

## 验证及边界

最新检查日志：`Logs/luowei-cloth-check.log`；结果：`Validation/LuoWeiImport/unity-checks.txt`。

通过真实 `Combatant.BuildSoldier` 路径隔离创建一名玩家，检查 21 种姿态、1008 个采样：待机、走、跑、持枪、上下瞄准、换弹、持枪/空手蹲下、持枪/空手趴下、机舱坐姿、自由落体、开伞、驾驶、治疗、投雷、左右出拳、游泳、死亡。另验证双手中性姿态下的掌心轴向、手掌与前臂夹角、四指方向、手部蒙皮与腕骨距离、归一化权重、骨骼有限性、蒙皮伸展、原动作驱动及运行时 LOD。截图使用每次姿势新烘焙的 CPU 网格，并包含双手近景。

双手中性姿态腕掌夹角均约 0.20°，掌面法线竖直分量均 1.000。最终构建日志 `Logs/luowei-cloth-build.log`：0 错误、0 警告。最终隔离验证峰值物理内存 59.26%，构建峰值 63.71%；准备、导入与验证均受 80% 停止线约束。

这些是单人物姿态及资源验证，不是整图、百人或每种枪械逐一的长时间无穿模承诺。保留了 AI 源模型的面部、衣褶与部分粗糙拓扑；没有新增面部表情、口型或高成本布料模拟。

## 重做步骤

1. `python Tools/inspect_luowei_fbx.py` 提取只读源数据与纹理。
2. 通过 `Tools/run_guarded_asset_tool.py` 执行 `python Tools/prepare_luowei_weights.py`，自动使用 `luowei_hand_fit.py` 重建手部拟合。
3. 同一保护脚本启动 Blender：`-b -t 2 --python-exit-code 1 --python Tools/rig_luowei_blender.py`。
4. 通过 `Tools/Invoke-MemoryGuardedUnity.ps1` 执行 `LuoWeiCharacterImport.Prepare`。
5. 同一 Unity 保护脚本加 `-Graphics` 执行 `LuoWeiCharacterCheck.Run`，检查结果及截图。
6. 确认游戏未运行后，执行 `LuoWeiCharacterCheck.Build` 原地更新唯一构建。

导入器只更新萝薇资源和对应 LOD 条目。不要执行旧的全量 `GithubCharacterImport.Prepare`。早期修正截图留作比较，以 FullRigCorrection 与最新发布清单为准。

## 肩部覆盖与纽扣定位修正

通过单独改变内袖诊断材质，确认肩头白条是内袖从披肩边缘露出。当前在现有肩部表面配置贴合的粉色嵌片，使用原图粉色材质，不增加几何宽度或叠加筒状网格。两颗独立金色纽扣由披肩角移至白色内搭腰部，左右对称且同高；射线定位衣身表面后留 1.5 mm 间隙，采用下方衣身蒙皮，手臂影响权重均为 0。定位记录见 Validation/LuoWeiImport/button-fit.json，对照图见 Validation/LuoWeiImport/ShoulderButtons/details-before-after.jpg。已重新导入、完成 21 姿态检查并更新唯一正式构建。


## 走跑衣服交叠修正

裙片原按正 X 对应左腿选择跟随目标，而导入后的左腿位于负 X，导致裙片跟错腿。本轮改为按实际髋部坐标选择同侧腿，中央前裙片则为两腿中抬起较高的一侧留出空间。追加独立抬左腿/右腿回归检查，两侧均得到同侧裙片抬起 43.2°、另一侧约 0.9°。

白色内袖的起始分界移至肘部附近，保留正常外露的白色蓬松前臂袖子。通过分别隐藏头发和腿部的隔离截图，确认裙面残留亮点是发梢穿出；为萝薇头发新增随髋部运动的腰臀碰撞球，沿用现有 VRM 弹簧求解，不新增布料模拟。

除 21 种姿态、1008 个采样外，另复查完整奔跑循环的 8 个相位、正面及侧面视图，并预热发梢模拟。对照图：Validation/LuoWeiImport/ClothMotion/cloth-before-after.jpg；循环总览：Validation/LuoWeiImport/ClothMotion/corrected-cycle.jpg。共享动作代码与动作资产未变；仅修改萝薇专属裙片跟随、角色资源及导入/检查工具。

## 左侧鬓发色块修复（已发布）

在无光照的材质颜色预览中复现截图左侧的肤色/深色斑块，确认来源是 AI 模型原色图将脸部颜色投射到了头发，而非实时阴影或蒙皮。通过正面射线命中 component 5 的头发表面并计算 UV，限定在原 4096² 色图的一小块区域修复 9,961 个像素；遮罩外像素保持逐字节一致。原始 FBX、网格、骨骼和绑定均未改动。

修复后的外部色图已同步到唯一可编辑 Blender 文件的打包纹理。`Tools/luowei_hair_atlas.py` 集成至现有生成流程，重新从源 FBX 导出时会重做这项局部修复。对照图 `Validation/LuoWeiImport/HairPatch/before-after.jpg`；报告 `Validation/LuoWeiImport/HairPatch/repair-report.json`。修复已原地发布到唯一 EXE，动画核查及发布结果见 `Validation/LuoWeiImport/AnimationAudit/STATUS.md`。

## 头发动态检查与修正（已发布）

`LuoWeiHairMotion` 仅为萝薇建立随角色平移、保留转身惯性的头发参照系；移动滞后最多 6 cm，传送、突变旋转或异常长帧会复位。原参照系完全跟随角色旋转，转身引起的额外摆动几乎为零；修正后的 60 FPS 转身序列发梢出现约 15.8 cm 的临时偏移，最后一秒恢复至对应待机轨迹。长距离传送误差仍低于 1 mm。

为自定义 FBX 的三组长发补上实际长度的模拟末端，并使用真实地面射线定位地面碰撞。碰撞间距按蒙皮后的宽发片校准，避免骨骼没穿地、发片却穿地；没有检测到附近地面时停用地面保护。原始 FBX、模型网格、蒙皮权重及主动画资源未修改。共享 `CharacterSpringBatch` 只增加萝薇专用参照系的接入；其他角色仍沿用原参照系。

`LuoWeiHairCheck.Run` 使用真实的批量弹簧求解器，单角色、小地板，覆盖待机、走、跑停、转身、跳跃、空降、传送、蹲伏。30/60/120 FPS 共 24 组、10,080 帧通过；所有头发骨长保持不变，伏地抽检长发蒙皮最低点分别为地面以上 3.42/3.30/3.29 cm。另复查 4 组实际蒙皮画面。报告：`Validation/LuoWeiImport/HairMotion/report.json`；日志：`Logs/luowei-hair-verified.log`，该轮峰值整机内存 60.3%。这些结果不代替所有地形或长期游玩的验证。

本轮此前的动画协调性修正已修改共享 `FemaleCharacterRig.cs`，保留 `AuthoredLocomotion.cs` 和原始待机/奔跑动作资产。最新发布边界以 `AnimationAudit/STATUS.md` 为准。



## 最新唯一构建

2026-11-22 已原地更新 `D:/Game/Stormfall/Stormfall.exe`，包含动画衔接、萝薇头发动态及左侧色块修复。最新构建为 0 错误、0 警告，峰值整机内存 66.4%；发布程序集与资源文件已核对。完整记录见 `Validation/LuoWeiImport/release-manifest.json`。此前各节日志和“不变”结论描述对应历史修正阶段，当前共享姿态代码变更以最新记录为准。
