# Female VRoid models with open redistribution terms

2026-11-04 cleanup: This is a historical attribution record. All seven obsolete
VRoid sources, imported dependencies and archives have been removed after all ten
runtime slots migrated to the current miHoYo roster. No current prefab references
the removed assets. See `Validation/model-cleanup.json` for the verified inventory.

The seven female avatar sources in `Models/` were downloaded from the OpenGameArt entry [VRoid Studio CC0 Models](https://opengameart.org/content/vroid-studio-cc0-models). That page identifies the VRoid Studio alpha samples as released under [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/). The page also links the VRoid Hub terms used by the exported VRM metadata.

The upstream page documents the original VRoid terms and the VRM 0.x format:

<https://vroid.pixiv.help/hc/en-us/articles/4402614652569-Do-VRoid-Studio-s-sample-models-come-with-conditions-of-use>

Included female source files and SHA-256 hashes:

- `Models/AvatarSample_D_Darkness.vrm` — `037951EA624FF5AB8EF302E00ABE74EDFE823F381F009A8455F962E62357D42A`
- `Models/AvatarSample_E.vrm` — `AEA824CC43A95DD022A57D460ED901534A45FC2AC195F26FFC4D0D5BEB0D7911`
- `Models/AvatarSample_F.vrm` — `D8EFF1ED09B41AFB94E30DA27997560FB901DDE925C813F835AB1986708521BB`
- `Models/AvatarSample_G.vrm` — `AD5750CE944B708155ABB7AC6807E19D7F5E73A939F0EE32DAF0539ACFCA57C0`
- `Models/Base_Female.vrm` — `1995F174F6C8F2211F3C56C9E5FE4F9DAF27EE5E648F129479582A259238149B`
- `Models/HairSample_Female.vrm` — `D9EF39F04E54B3684D31A8DB47EFE4C2537B80F1BC15DEDCE3AE3D1D2ACEBDA2`
- `Models/Sendagaya_Shino.vrm` — `F11B2648E7E588AE171AD1C32E465F84E5B130B1D1789E3A3702946C0981D2A9`

The VRM metadata for D_Darkness is `CC0`. E, G, HairSample Female and Sendagaya Shino carry the VRoid Hub license URL with commercial use and redistribution allowed; the source page and URL are retained here for auditability.

Historically, `AnimeFemale_A.prefab` through `AnimeFemale_G.prefab` used these imports.
Those slots now reference replacement models; the old imports are no longer included.
The male source archive is not part of the project.

The VRM importer is the local UniVRM 0.131.3 package under `Packages/com.vrmc.gltf` and `Packages/com.vrmc.univrm`, licensed under MIT; see each package's `LICENSE.md`.

2026-10-19 correction: Sakurada_Fumiriya was incorrectly listed as female. Its source, imported dependencies, archive and runtime prefab have been removed from this project. Slot F now uses the explicitly female HairSample_Female source from the same OpenGameArt page. Filename matching alone is not proof of character identity.
