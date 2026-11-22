using UnityEngine;

namespace Stormfall
{
    public partial class StormGame
    {
        public bool nightBattle;
        bool nightVisionEnabled;
        public const float DayNightCycleSeconds=720;
        public float DayNightClock{get;private set;}
        public bool DayNightEnabled=>nightBattle&&state!=MatchState.Menu&&!IsArena;
        // Four minutes of initial daylight, 90-second dusk, 150-second night,
        // 90-second dawn, then daylight until the next cycle. Pauses stop this clock.
        public static float DarknessAt(float seconds)
        {
            float t=Mathf.Repeat(seconds,DayNightCycleSeconds);
            if(t<240||t>=570)return 0;
            if(t<330)return Mathf.SmoothStep(0,1,(t-240)/90);
            if(t<480)return 1;
            return Mathf.SmoothStep(1,0,(t-480)/90);
        }
        public float NightAmount=>DayNightEnabled?DarknessAt(DayNightClock):0;
        public bool NightActive=>DayNightEnabled&&NightAmount>=.55f;
        public string DayNightLabel
        {
            get{float t=Mathf.Repeat(DayNightClock,DayNightCycleSeconds);return t<240||t>=570?"日间 · 昼夜交替":t<330?"黄昏 · 即将入夜":t<480?"夜间 · 夜视仪 [N]":"黎明 · 天色渐亮";}
        }
        internal void ResetDayNight(){DayNightClock=0;nightVisionEnabled=false;}
        public void TickDayNight(float dt)
        {
            if(!InMatch||paused||!DayNightEnabled)return;
            bool vision=NightVisionActive;
            DayNightClock=Mathf.Repeat(DayNightClock+Mathf.Max(0,dt),DayNightCycleSeconds);
            if(!NightActive)nightVisionEnabled=false;
            VisualLighting.ApplyCycle(world);
            if(vision!=NightVisionActive&&cam)cam.GetComponent<VisualPipeline>()?.ResetTemporal("dawn goggles off");
        }
        public float NightDetectionRange(float daytimeRange,bool goggles)=>Mathf.Lerp(daytimeRange,Mathf.Min(daytimeRange,goggles?170:35),NightAmount);
        public bool NightVisionActive=>NightActive&&player&&!player.dead&&player.hasNightVision&&nightVisionEnabled;
        public void SetNightVision(bool enabled)
        {
            nightVisionEnabled=enabled&&NightActive&&player&&player.hasNightVision&&!player.dead;
            if(cam)cam.GetComponent<VisualPipeline>()?.ResetTemporal("night vision");
        }
        public void ToggleNightVision()
        {
            if(!NightActive){Toast("天色尚亮，入夜后可开启夜视仪");return;}
            if(!player||!player.hasNightVision){Toast("先搜集夜视仪：城区与野外物资点均有刷新");return;}
            SetNightVision(!nightVisionEnabled);Toast(NightVisionActive?"夜视仪已开启 [N]":"夜视仪已关闭 [N]");
        }
        void SpawnNightSupplies()
        {
            if(!DayNightEnabled)return;
            // Add physical items without replacing the existing guns, ammunition or sights.
            // Stratify by district, and include rural ground-level supply sites.
            int[] counts=new int[25];int rural=0;
            foreach(var anchor in world.lootAnchors)
            {
                if(!anchor.groundFloor)continue;
                int district=0;float nearest=float.PositiveInfinity;
                for(int i=0;i<25;i++){float d=(world.districts[i]-new Vector2(anchor.position.x,anchor.position.z)).sqrMagnitude;if(d<nearest){nearest=d;district=i;}}
                bool wild=nearest>450*450;
                if(wild){if(rural++%5!=0)continue;}else if(counts[district]++%12!=0)continue;
                var item=SpawnLoot(anchor.position,LootKind.NightVision);item.environmental=true;item.anchor=anchor;item.transform.rotation=anchor.rotation;
            }
        }
    }
}
