# 新增五位角色

通过 GitHub 的 yuri-kiss/genshin-models 索引获取官方活动分发包，仅下载模型包，不克隆或执行外部项目。

- Raiden Shogun：https://activity.hdslb.com/blackboard/static/20240827/d32c2bb79f59192cb072d7bf79b61c6d/niwXpFdhmh.zip
- Kamisato Ayaka：https://activity.hdslb.com/blackboard/static/20231215/55e5deafb5be7f1eeac6f9bd4da51855/vikaFqeOG0.zip
- Yoimiya：https://activity.hdslb.com/blackboard/static/20231215/55e5deafb5be7f1eeac6f9bd4da51855/c8VFQlwc9I.zip
- Ganyu：https://activity.hdslb.com/blackboard/static/20230407/c84ef0977c17fb1198f6887261fea35f/Igy2PzFSEP.zip
- Yae Miko：https://activity.hdslb.com/blackboard/static/20240126/c84ef0977c17fb1198f6887261fea35f/RLvmRWtZCk.zip

保留 SourceAssets 下原始服装、贴图和原作者说明。SHA-256 与来源见 Validation/TitleRoster/download-manifest.json。

使用 PmxCharacterImport.PrepareRoster 归一骨架、转换材质并接入 C–G 槽位；这些模型使用本项目的动作重定向，并非原作完整动画。十名角色的行走和奔跑统一使用 HumanoidRun，按移动速度调整播放速率，待机动作保留。
