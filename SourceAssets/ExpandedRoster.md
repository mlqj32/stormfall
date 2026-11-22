# 新增五名角色（总计 15 名）

通过 GitHub 的 yuri-kiss/genshin-models 索引定位官方活动模型分发地址，仅下载角色模型包，没有克隆或执行仓库代码。

- 芙宁娜：槽位 K；https://activity.hdslb.com/blackboard/maxfiles/0f4535f9a7f8f347c1b6cba53cf05c5c/1739252305157.zip
- 娜维娅：槽位 L；https://activity.hdslb.com/blackboard/maxfiles/0f4535f9a7f8f347c1b6cba53cf05c5c/1745551397694.zip
- 妮露：槽位 M；https://activity.hdslb.com/blackboard/static/20240716/47cd746cc81b48cbb337ce6f1976bcab/gxcFXsEfk3.zip
- 申鹤：槽位 N；https://activity.hdslb.com/blackboard/static/20250604/c6e19b806b80786dbd92b712c3f459cf/e5DWSRLbeF.zip
- 珊瑚宫心海：槽位 O；https://activity.hdslb.com/blackboard/static/20230628/c84ef0977c17fb1198f6887261fea35f/lzKSMKdj5m.zip

原始 PMX、所需纹理和原作者说明保留于 SourceAssets 对应角色的 Official 目录；归一化骨架与运行时材质保留于 Assets/ThirdParty/PmxCharacters。下载归档哈希见 Validation/WaterRoster/download-manifest.json。

五名角色均使用项目现有 Humanoid 待机及共享移动动作，通过改变播放速度区分走、跑；不是原作完整战斗动画。15 名角色都可在标题页选择。大逃杀 AI 使用完整名单，团竞按局轮换角色分布并在复活后保留角色。模型权益归原权利人；索引仓库代码许可证不代替角色模型说明。

当前 15 人均为女性角色。N/O 槽位曾由申鹤、迪希雅替代旧男角色，旧男角色 LOD 移出 Resources，运行时目录与 LOD catalog 不再引用。对应下载来源和哈希见 Validation/FemaleOnly/download-manifest.json。

按少女风格要求，B 槽位的黄泉改为芭芭拉，O 槽位的迪希雅改为珊瑚宫心海，原角色及其提取网格的 LOD 已移出 Resources/catalog。芭芭拉官方模型来源：https://activity.hdslb.com/blackboard/static/20211215/279f2a710d12c63fc8bc0aeb4e1a3556/B7hWzJaTI9.zip 。两名新角色的下载哈希见 Validation/YouthfulRoster/download-manifest.json；同样只沿用项目现有共享动作，不包含原作完整战斗动画。

为统一角色来源，I/J 槽位的流萤、符玄分别改为绮良良、莱依拉，当前 15 人全部为原神女性角色。两名旧角色的 FBX 和提取网格不再由运行时预制体或 LOD catalog 引用；对应独立 LOD 已移出 Resources。

- 绮良良：https://activity.hdslb.com/blackboard/static/20240716/47cd746cc81b48cbb337ce6f1976bcab/t6XFqd4WXO.zip ，使用人形绮良良.pmx，不使用变身形态。
- 莱依拉：https://activity.hdslb.com/blackboard/static/20240509/c84ef0977c17fb1198f6887261fea35f/sixWSyZVHf.zip 。

下载哈希及模型选择见 Validation/GenshinRoster/download-manifest.json，构建和轻量角色验证见同目录 release-manifest.json。
