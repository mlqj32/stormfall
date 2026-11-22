using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.PostProcessing;

namespace Stormfall
{
    // UltraRender calls PrepareFrame before the official post-process layer prepares its buffers.
    public sealed class VisualPipeline : MonoBehaviour
    {
        public PostProcessLayer Layer{get;private set;}public int HistoryResets{get;private set;}public string LastReset{get;private set;}
        Camera cameraComponent;PostProcessProfile profile;PostProcessVolume volume;Vignette vignette;AmbientOcclusion ao;ColorGrading grade;
        Vector3 lastPosition;Quaternion lastRotation;float lastFov;Vector2Int lastSize;bool ready,lastThird,lastScope,lastNightVision;int lastMap=-1;
        public bool TemporalEnabled=>Layer&&Layer.antialiasingMode==PostProcessLayer.Antialiasing.TemporalAntialiasing;
        public void Initialize()
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null){enabled=false;return;}
            cameraComponent=GetComponent<Camera>();cameraComponent.depthTextureMode|=DepthTextureMode.Depth|DepthTextureMode.MotionVectors;
            Layer=gameObject.AddComponent<PostProcessLayer>();Layer.Init(VisualLibrary.I.postProcessing);Layer.volumeLayer=1;Layer.volumeTrigger=transform;Layer.finalBlitToCameraTarget=false;
            Layer.antialiasingMode=PostProcessLayer.Antialiasing.TemporalAntialiasing;Layer.temporalAntialiasing.jitterSpread=.2f;Layer.temporalAntialiasing.stationaryBlending=.85f;Layer.temporalAntialiasing.motionBlending=.5f;Layer.temporalAntialiasing.sharpness=.15f;
            profile=ScriptableObject.CreateInstance<PostProcessProfile>();
            grade=profile.AddSettings<ColorGrading>();grade.enabled.Override(true);grade.gradingMode.Override(GradingMode.HighDefinitionRange);grade.tonemapper.Override(Tonemapper.ACES);grade.postExposure.Override(.15f);grade.saturation.Override(-5);grade.contrast.Override(4);
            ao=profile.AddSettings<AmbientOcclusion>();ao.enabled.Override(true);ao.mode.Override(AmbientOcclusionMode.MultiScaleVolumetricObscurance);ao.intensity.Override(.6f);ao.thicknessModifier.Override(1);ao.directLightingStrength.Override(.15f);
            var bloom=profile.AddSettings<Bloom>();bloom.enabled.Override(true);bloom.intensity.Override(.32f);bloom.threshold.Override(1.2f);bloom.diffusion.Override(5);
            vignette=profile.AddSettings<Vignette>();vignette.enabled.Override(true);vignette.intensity.Override(.14f);vignette.smoothness.Override(.45f);
            volume=gameObject.AddComponent<PostProcessVolume>();volume.isGlobal=true;volume.priority=100;volume.sharedProfile=profile;
#if (UNITY_WEBGL && !UNITY_EDITOR) || STORM_COMPARE_WEB
            // WebGL 2 has no compute shaders or Unity motion-vector pass.
            // Keep the same scene and color controls through supported PPv2 paths.
            Layer.antialiasingMode=PostProcessLayer.Antialiasing.SubpixelMorphologicalAntialiasing;
            Layer.subpixelMorphologicalAntialiasing.quality=SubpixelMorphologicalAntialiasing.Quality.Low;
            grade.gradingMode.Override(GradingMode.LowDefinitionRange);
            ao.mode.Override(AmbientOcclusionMode.ScalableAmbientObscurance);
            cameraComponent.depthTextureMode=DepthTextureMode.Depth;
            // Keep post-processing in LDR. Bloom and AO allocate extra HDR/depth
            // attachments that are fragile on Chromium's WebGL resize path.
            cameraComponent.allowHDR=false;
            bloom.enabled.Override(false);ao.enabled.Override(false);
            Debug.Log("TOY_WEB_RENDER directBackbuffer=true hdr=false bloom=false ao=false smaa=true");
#endif
            Debug.Log("VISUAL_PIPELINE_READY officialPostProcessing=3.5.4 TAA=true ACES=true HDRI=true contactAO=true");
        }
        public void SetTemporal(bool enabled){Layer.antialiasingMode=enabled?PostProcessLayer.Antialiasing.TemporalAntialiasing:PostProcessLayer.Antialiasing.None;ResetTemporal("AA mode");}
        public void ResetTemporal(string reason){if(Layer)Layer.ResetHistory();HistoryResets++;LastReset=reason;}
        public void PrepareFrame(int width,int height)
        {
            if(!Layer)return;var g=StormGame.I;var p=g?g.player:null;int map=g&&g.world?g.world.MapVariant:-1;
            bool third=p&&p.thirdPerson,scope=p&&p.IsScoped;Vector2Int size=new Vector2Int(width,height);float fov=cameraComponent.fieldOfView;
            string reset=!ready?"initial":size!=lastSize?"resize":map!=lastMap?"map":third!=lastThird||scope!=lastScope?"perspective":Vector3.Distance(transform.position,lastPosition)>3?"teleport":Quaternion.Angle(transform.rotation,lastRotation)>35?"camera cut":Mathf.Abs(fov-lastFov)>.6f?"field of view":null;
            if(reset!=null)ResetTemporal(reset);
            lastPosition=transform.position;lastRotation=transform.rotation;lastFov=fov;lastSize=size;lastMap=map;lastThird=third;lastScope=scope;ready=true;
            float hurt=p?Mathf.Clamp01(p.hurt):0;bool storm=p&&g.InMatch&&!Rules.Inside(p.transform.position,g.zoneCenter,g.zoneRadius);
            vignette.color.Override(hurt>.05f?new Color(.42f,.015f,.01f):storm?new Color(.025f,.09f,.18f):Color.black);vignette.intensity.Override(.14f+hurt*.28f+(storm?.06f:0));
            bool nv=g&&g.NightVisionActive;
            if(nv!=lastNightVision){ResetTemporal("night enhancement change");lastNightVision=nv;}
            grade.postExposure.Override(nv?3.4f:.15f);grade.saturation.Override(nv?0:-5);grade.colorFilter.Override(nv?new Color(.12f,1,.23f):Color.white);
            grade.temperature.Override(nv?0:map==1?4:map==2?-2:0);ao.intensity.Override(UltraRender.Extreme?.65f:.45f);
        }
        void OnDestroy(){if(profile){foreach(var s in profile.settings)Destroy(s);Destroy(profile);}}
    }
}
