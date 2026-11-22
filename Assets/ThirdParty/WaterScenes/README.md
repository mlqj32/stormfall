# WaterScenes portable resources

Source: D:/Unity/project/WaterScenes (Unity HDRP Water Sample Scenes).
Copied only FoamSurface.png and WaveFoam_N.tga, with the original LICENCE.md.
No trees, scene, lightmaps, HDRP scripts or packages were copied.

Stormfall uses the Built-in renderer. WaterSceneSurface and Stormfall/Water are
project-specific adaptations: shared near/far meshes, sampled wave normals,
depth-based shallow/deep tint and shoreline foam, sun glint and environment
reflection. Original HDRP settings used as references: scattering/refraction
colors, absorption 3.6 m, foam amount .934, foam tiling .2, smoothness .81656 to
.52029 over distance, daylight 6000 K and ground tint. Wave geometry is bounded
near the camera. Scene depth provides transparent shallow water; this is not
HDRP's native refraction, FFT simulation, volumetric scattering or baked GI.

Lighting Volumes, EV100 exposure, physical light units, native WaterSurface and
baked lightmaps cannot be pasted into this Built-in procedural world. Existing
ACES/TAA, diffuse skylight, fog visibility distances and day/night timing remain
in place; source daylight temperature and normalized ground bounce are adapted.
