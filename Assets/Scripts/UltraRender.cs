using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    // Supersample the scene within the selected pixel budget; keep HUD at native output resolution.
    // Default to native pixels. Optional supersampling only uses spare GPU budget;
    // adaptive quality never turns the distant world into a sub-native image.
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(-50)]
    public sealed class UltraRender : MonoBehaviour
    {
        Camera sceneCamera;RenderTexture scene;
        readonly FrameTiming[] timingBuffer=new FrameTiming[1];
        public static bool Extreme {get;private set;}
        public static bool Adaptive {get;private set;}
        public static float FpsTarget {get;private set;}
        public static string QualityName=>Extreme?"超采样高清":"原生高清";
        public static float ScaleCap=>Extreme?1.5f:1f;
        public static float ScaleFloor=>1f;
        public Vector2Int RenderSize=>scene?new Vector2Int(scene.width,scene.height):new Vector2Int(Screen.width,Screen.height);
        public float CurrentScale=>scene&&Screen.width>0?scene.width/(float)Screen.width:1f;
        static float fixedScale;
        static float adaptiveScale;static double gpuEma;static double cpuEma;static int warmup;static float lastAdapt;static float baseScale;static float nextAdapt;static float lastResize;static int overStreak,underStreak;
        public static void ApplyQuality()
        {
            Extreme=PlayerPrefs.GetInt("storm.render.supersample",0)==1;
            if(System.Array.Exists(System.Environment.GetCommandLineArgs(),s=>s=="-storm-render-balanced"))Extreme=false;
            if(System.Array.Exists(System.Environment.GetCommandLineArgs(),s=>s=="-storm-render-extreme"))Extreme=true;
            Adaptive=PlayerPrefs.GetInt("storm.render.adaptive",1)==1;
            if(System.Array.Exists(System.Environment.GetCommandLineArgs(),s=>s=="-storm-render-static"))Adaptive=false;
            FpsTarget=PlayerPrefs.GetFloat("storm.render.fpsTarget.highfps",120f);
#if (UNITY_WEBGL && !UNITY_EDITOR) || STORM_COMPARE_WEB
            FpsTarget=PlayerPrefs.GetFloat("toy.render.fpsTarget",120f);
#endif
            string[] args=System.Environment.GetCommandLineArgs();
            for(int i=0;i<args.Length-1;i++)if(args[i]=="-storm-fps-target"&&float.TryParse(args[i+1],out float parsed))FpsTarget=Mathf.Clamp(parsed,30f,120f);
            fixedScale=0;
            for(int i=0;i<args.Length-1;i++)if(args[i]=="-storm-render-scale"&&float.TryParse(args[i+1],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out float scale)){fixedScale=Mathf.Clamp(scale,1f,1.5f);Adaptive=false;}
            QualitySettings.antiAliasing=0;QualitySettings.anisotropicFiltering=AnisotropicFiltering.ForceEnable;
            QualitySettings.globalTextureMipmapLimit=0;QualitySettings.maximumLODLevel=0;
            QualitySettings.shadows=ShadowQuality.All;QualitySettings.shadowResolution=ShadowResolution.VeryHigh;
            QualitySettings.shadowDistance=320;QualitySettings.shadowCascades=4;QualitySettings.shadowCascade4Split=new Vector3(.06f,.18f,.42f);
            QualitySettings.pixelLightCount=8;QualitySettings.realtimeReflectionProbes=false;QualitySettings.softParticles=false;QualitySettings.skinWeights=SkinWeights.FourBones;
            SetExtreme(Extreme,false);
        }
        public static void SetExtreme(bool value,bool save=true)
        {
            Extreme=value;QualitySettings.lodBias=value?1.6f:1.25f;QualitySettings.shadowDistance=value?300:220;
            // 4096 on both tiers: an 8192 custom-resolution atlas spends 4x the shadow texels of
            // 4096 with no visible difference past the engagement ranges (105–140 m AI, 450 m band).
            if(RenderSettings.sun)RenderSettings.sun.shadowCustomResolution=4096;
#if (UNITY_WEBGL && !UNITY_EDITOR) || STORM_COMPARE_WEB
            QualitySettings.shadowResolution=ShadowResolution.High;QualitySettings.shadowCascades=2;
            Texture.SetGlobalAnisotropicFilteringLimits(1,value?8:4);
            QualitySettings.shadowDistance=value?180:140;
            if(RenderSettings.sun)RenderSettings.sun.shadowCustomResolution=2048;
#endif
            adaptiveScale=0; // restart at native resolution after every budget change
            if(save){PlayerPrefs.SetInt("storm.render.supersample",value?1:0);PlayerPrefs.Save();}
        }
        public static void SetAdaptive(bool value,bool save=true)
        {
            Adaptive=value;adaptiveScale=0;fastEma();
            if(save){PlayerPrefs.SetInt("storm.render.adaptive",value?1:0);PlayerPrefs.Save();}
        }
        public static void SetFpsTarget(float value,bool save=true)
        {
            FpsTarget=Mathf.Clamp(value,30f,120f);fastEma();
            if(save){
#if (UNITY_WEBGL && !UNITY_EDITOR) || STORM_COMPARE_WEB
                PlayerPrefs.SetFloat("toy.render.fpsTarget",FpsTarget);
                Application.targetFrameRate=Mathf.RoundToInt(FpsTarget);
#else
                PlayerPrefs.SetFloat("storm.render.fpsTarget.highfps",FpsTarget);
#endif
                PlayerPrefs.Save();}
        }
        static void fastEma(){overStreak=0;underStreak=0;gpuEma=0;cpuEma=0;warmup=12;lastAdapt=Time.unscaledTime+1f;nextAdapt=Time.unscaledTime+4f;}
        void OnEnable(){fastEma();EnsureTarget();}
        void Update(){EnsureTarget();Adapt();}
        void OnPreCull()
        {
            var pipeline=GetComponent<VisualPipeline>();
            if(pipeline)pipeline.PrepareFrame(scene?scene.width:Screen.width,scene?scene.height:Screen.height);
        }
        // Allocate before camera/PP begin culling: changing target size in OnPreCull
        // leaves Unity's already allocated depth buffer at the old dimensions.
        void EnsureTarget()
        {
#if (UNITY_WEBGL && !UNITY_EDITOR) || STORM_COMPARE_WEB
            // Let Unity own the browser backbuffer. A second HDR target presented
            // by OnGUI can leave WebGL framebuffer state invalid after a canvas resize.
            if(!sceneCamera)sceneCamera=GetComponent<Camera>();
            sceneCamera.allowHDR=false;sceneCamera.allowMSAA=false;
            return;
#else
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return;
            if(!sceneCamera)sceneCamera=GetComponent<Camera>();
            float pixelBudget=Extreme?8294400f:6553600f;
            baseScale=Mathf.Max(1,Mathf.Min(ScaleCap,Mathf.Sqrt(pixelBudget/Mathf.Max(1,(float)Screen.width*Screen.height))));
            baseScale=Mathf.Min(baseScale,SystemInfo.maxTextureSize/(float)Mathf.Max(Screen.width,Screen.height));
            // Native resolution is the floor; optional supersampling uses spare GPU time.
            float scale=!Adaptive?Mathf.Max(1,baseScale):adaptiveScale<=0?1f:Mathf.Clamp(adaptiveScale,Mathf.Min(ScaleFloor,baseScale),baseScale);
            if(fixedScale>0)scale=fixedScale;
            int w=Mathf.Max(1,Mathf.RoundToInt(Screen.width*scale)),h=Mathf.Max(1,Mathf.RoundToInt(Screen.height*scale));
            if(scene&&scene.width==w&&scene.height==h)return;
            var format=SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)?RenderTextureFormat.ARGBHalf:RenderTextureFormat.ARGB32;
            Release();scene=new RenderTexture(w,h,24,format){name="Temporal HDR scene",antiAliasing=1,filterMode=FilterMode.Bilinear,useMipMap=false};scene.Create();
            sceneCamera.targetTexture=scene;sceneCamera.allowMSAA=false;sceneCamera.allowHDR=true;
            lastResize=Time.unscaledTime;
            Debug.Log("STORM_ULTRA_RENDER output="+Screen.width+"x"+Screen.height+" internal="+w+"x"+h+" taa=true hdr=true adaptive="+(Adaptive?"on target="+Mathf.RoundToInt(FpsTarget)+"fps":"off"));
#endif
        }
        void Adapt()
        {
#if (UNITY_WEBGL && !UNITY_EDITOR) || STORM_COMPARE_WEB
            return;
#else
            if(!Adaptive||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return;
            if(warmup<12){warmup++;return;}
            FrameTimingManager.CaptureFrameTimings();
            var timings=timingBuffer;
            if(FrameTimingManager.GetLatestTimings(1,timings)>0&&timings[0].gpuFrameTime>0)
            {
                gpuEma=gpuEma<=0?timings[0].gpuFrameTime:Mathf.Lerp((float)gpuEma,(float)timings[0].gpuFrameTime,.2f);
                if(timings[0].cpuFrameTime>0)cpuEma=cpuEma<=0?timings[0].cpuFrameTime:Mathf.Lerp((float)cpuEma,(float)timings[0].cpuFrameTime,.2f);
            }
            else
            {
                double wall=Time.unscaledDeltaTime*1000;
                gpuEma=gpuEma<=0?wall:Mathf.Lerp((float)gpuEma,(float)wall,.2f);
            }
            // Rebuild frames allocate a new target and reset TAA history; keep both timers
            // out of the decision until the pipeline settles again.
            if(Time.unscaledTime-lastResize<1.2f)return;
            if(Time.unscaledTime<nextAdapt)return;
            nextAdapt=Time.unscaledTime+2.5f; // a slow cadence means at most a few target rebuilds per minute
            if(adaptiveScale<=0||adaptiveScale>baseScale)adaptiveScale=Mathf.Min(1,baseScale);
            if(gpuEma<=0)return;
            float budget=1000f/Mathf.Max(30f,FpsTarget),before=adaptiveScale;
            bool cpuBound=cpuEma>0&&cpuEma>gpuEma*1.2f;
            double pole=cpuEma>0?Mathf.Max((float)gpuEma,(float)cpuEma):gpuEma;
            if(gpuEma>budget*1.12f&&!cpuBound)
            {
                underStreak=0;overStreak++;
                // Jump directly to the pixel budget the GPU actually sustains: resolving in a
                // few hard steps costs fewer target rebuilds than a long staircase of them.
                if(overStreak>=2)
                {
                    adaptiveScale=adaptiveScale*Mathf.Clamp(Mathf.Sqrt((float)(budget/gpuEma)),.5f,1f);
                    adaptiveScale=Mathf.Clamp(adaptiveScale,Mathf.Min(ScaleFloor,baseScale),baseScale);
                    if(Mathf.Abs(adaptiveScale-before)>=.03f)EnsureTarget();
                }
            }
            else
            {
                overStreak=0;
                if(pole<budget*.85f)
                {
                    underStreak++;
                    if(underStreak>=2){underStreak=0;adaptiveScale=Mathf.Min(baseScale,adaptiveScale*1.07f);}
                }
                else underStreak=0;
            }
            adaptiveScale=Mathf.Clamp(adaptiveScale,Mathf.Min(ScaleFloor,baseScale),baseScale);
            // gradual climb still applies between rebuilds
            if(Mathf.Abs(adaptiveScale-before)>=.045f)EnsureTarget();
#endif
        }
        void OnGUI()
        {
            if(!scene)return;var matrix=GUI.matrix;var color=GUI.color;
            GUI.depth=100;GUI.matrix=Matrix4x4.identity;GUI.color=Color.white;
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),scene,ScaleMode.StretchToFill,false);
            GUI.matrix=matrix;GUI.color=color;
        }
        void Release(){if(sceneCamera)sceneCamera.targetTexture=null;if(scene){scene.Release();Destroy(scene);scene=null;}}
        void OnDisable(){Release();}
    }
}
