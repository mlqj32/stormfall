# Selectively imported character assets

Imported for this project's local learning use at the user's request, 2026-11-03. No external project scripts, executables, networking SDKs or settings were installed. The gameplay code and conversion scripts in Stormfall were written locally.

## Sources

- **Hu Tao / 原神·胡桃**: [Xymoh/GenshinAR](https://github.com/Xymoh/GenshinAR), `Assets/Animations&Models/HuTao/HuTao@Base.fbx` and the three original face/hair/clothing textures. That project's README links the original official MMD distribution campaigns and states its demonstration animations come from Mixamo. The dancing/kicking demonstration clips are retained only in the download audit folder, not used as gameplay movement.
- **Acheron / 崩坏：星穹铁道·黄泉**: [FUS0ON/Acheron-Desert-Walking-Simulator](https://github.com/FUS0ON/Acheron-Desert-Walking-Simulator), `Assets/Acheron form garysmode/ahceron.fbx` and its textures. This is a community FBX conversion with ValveBiped-style bone names, not a native original-game animation package.
- **Movement clips**: the same Acheron repository's `Assets/Photon/PhotonUnityNetworking/Demos/Shared Assets/Animations/HumanoidIdle.fbx`, `HumanoidWalk.fbx`, and `HumanoidRun.fbx`. These are humanoid sample locomotion clips bundled in that project's demo assets; they are not Honkai or Genshin original movement animations. Only these three FBXs and their importer metadata are used; Photon itself was not imported.

Model characters and original artwork belong to their respective rights holders (miHoYo/HoYoverse). GitHub hosting and project source visibility do not change the original asset terms or make these files unrestricted open-source assets. Upstream README and exact source URLs, sizes, Git blob hashes, and local SHA-256 values are retained in `Validation/GithubCharacters/Research` and `download-manifest.json`.

## Local conversion

`GithubCharacterImport` validates Humanoid mappings, normalizes bone axes with the installed UniVRM utility, rebuilds MToon materials with original textures, and saves persistent meshes/avatars. Skinned accessory renderers without facial morphs are merged with remapped bone weights; facial morph meshes remain intact. Minimal hair spring chains are configured locally, not copied from original-game physics. Offline LOD generation uses the existing meshoptimizer workflow.

Runtime slots A/B use the prepared Hu Tao/Acheron prefabs. The other five female models remain in the roster. All valid humanoids can share the retargeted idle/walk/run library. The existing procedural and IK layer still supplies crouch/prone, aiming, weapon grips, healing, swimming, driving, and airborne poses. This is not the original games' complete animation/effects system.

## Other downloaded candidates

[shemereverie/FPS3D_For_Dzmm](https://github.com/shemereverie/FPS3D_For_Dzmm) supplies a 20 MB web resource archive. Its Belle / 绝区零·铃 and Stelle / 星 model arrays, bones, weights, and textures were decoded into `Validation/GithubCharacters/Downloads/WebModels` by reading base64/zlib data; no repository JavaScript or batch files were executed. Those files lack a complete authored gameplay animation set and remain candidates outside Unity's build assets.
