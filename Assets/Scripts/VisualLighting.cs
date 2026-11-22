using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    public static class VisualLighting
    {
        public static void Apply(IslandWorld world)
        {
            int map=world.MapVariant;var library=VisualLibrary.I;
            if(!world.menuSky)world.menuSky=new Material(Shader.Find("Stormfall/SeamlessSky")){name="Scanned daylight environment"};var sky=world.menuSky;sky.SetTexture("_MainTex",library.sky);sky.SetFloat("_Exposure",map==1?1.05f:map==2?.72f:.9f);sky.SetFloat("_Rotation",35);
            RenderSettings.skybox=sky;ApplyDiffuseDaylight(map);
            RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;RenderSettings.customReflectionTexture=library.reflection;RenderSettings.reflectionIntensity=map==2?.7f:.85f;RenderSettings.reflectionBounces=1;
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=map==1?.00014f:map==2?.00032f:.00020f;
            RenderSettings.fogColor=map==1?new Color(.67f,.63f,.54f):map==2?new Color(.53f,.62f,.62f):new Color(.64f,.70f,.75f);
            if(!world.menuSun)world.menuSun=new GameObject("Authored daylight sun").AddComponent<Light>();var sun=world.menuSun;sun.transform.SetParent(world.transform,false);sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(map==1?54:map==2?43:38,-38,0);
            sun.color=map==1?new Color(1,.94f,.83f):map==2?new Color(.96f,.98f,1):new Color(1,.97f,.9f);sun.intensity=map==1?1.35f:map==2?1.05f:1.2f;
            sun.useColorTemperature=true;sun.colorTemperature=map==1?5600:map==2?6500:6000; // WaterScenes island uses 6000 K.
            // Independent instanced shadow meshes need enough depth separation from
            // their receiving floors; the old bias produced moving moire patches.
            sun.shadows=LightShadows.Soft;sun.shadowCustomResolution=4096;sun.shadowBias=.06f;sun.shadowNormalBias=.22f;sun.shadowStrength=.9f;RenderSettings.sun=sun;
#if (UNITY_WEBGL && !UNITY_EDITOR) || STORM_COMPARE_WEB
            sun.shadowCustomResolution=2048;
#endif
            ApplyCycle(world);
        }
        public static void ApplyCycle(IslandWorld world)
        {
            if(!world||!world.menuSun||!world.menuSky)return;
            int map=world.MapVariant;float night=StormGame.I?StormGame.I.NightAmount:0;
            var sun=world.menuSun;world.menuSky.SetFloat("_Night",night);
            sun.transform.rotation=Quaternion.Euler(Mathf.Lerp(map==1?54:map==2?43:38,32,night),-38,0);
            sun.color=Color.Lerp(map==1?new Color(1,.94f,.83f):map==2?new Color(.96f,.98f,1):new Color(1,.97f,.9f),new Color(.55f,.68f,1),night);
            sun.intensity=Mathf.Lerp(map==1?1.35f:map==2?1.05f:1.2f,.18f,night);
            var day=DayProbe(map);var dark=new SphericalHarmonicsL2();dark.AddAmbientLight(new Color(.075f,.095f,.14f));
            for(int color=0;color<3;color++)for(int coefficient=0;coefficient<9;coefficient++)day[color,coefficient]=Mathf.Lerp(day[color,coefficient],dark[color,coefficient],night);
            RenderSettings.ambientProbe=day;
            RenderSettings.fogColor=Color.Lerp(map==1?new Color(.67f,.63f,.54f):map==2?new Color(.53f,.62f,.62f):new Color(.64f,.70f,.75f),new Color(.018f,.027f,.045f),night);
            RenderSettings.fogDensity=Mathf.Lerp(map==1?.00014f:map==2?.00032f:.00020f,.00028f,night);
            RenderSettings.reflectionIntensity=Mathf.Lerp(map==2?.7f:.85f,.08f,night);
        }
        static readonly SphericalHarmonicsL2[] dayProbes=new SphericalHarmonicsL2[4];
        static readonly bool[] hasProbe=new bool[4];
        static SphericalHarmonicsL2 DayProbe(int map)
        {
            if(hasProbe[map])return dayProbes[map];
            Color bounce=map==1?new Color(.65f,.61f,.52f):map==2?new Color(.48f,.57f,.53f):new Color(.60f,.64f,.70f);
            var probe=new SphericalHarmonicsL2();probe.AddAmbientLight(bounce);
            probe.AddDirectionalLight(Vector3.up,new Color(.55f,.67f,.85f),.35f);
            // WaterScenes ground tint, normalized for the existing Built-in exposure.
            // Keep the separate bright skylight for facade and enemy readability.
            Color groundBounce=new Color(.122641504f,.1043775f,.09313812f)*2.5f;
            probe.AddDirectionalLight(Vector3.down,map==1?new Color(.65f,.48f,.28f):groundBounce,.12f);
            dayProbes[map]=probe;hasProbe[map]=true;return probe;
        }
        public static void ApplyDiffuseDaylight(int map)
        {
            // The HDR panorama includes a hot sun. Using that lobe again for diffuse
            // ambient produced a ~10:1 horizontal imbalance and black shaded facades.
            // Author diffuse skylight / ground bounce separately from sun and HDR specular.
            RenderSettings.ambientMode=AmbientMode.Custom;RenderSettings.ambientIntensity=1;RenderSettings.ambientProbe=DayProbe(map);
        }
    }
}
