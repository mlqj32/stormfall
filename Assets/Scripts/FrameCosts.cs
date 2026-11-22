using System.Diagnostics;

namespace Stormfall
{
    // Enabled only by the opt-in performance harness, never by normal play.
    public static class FrameCosts
    {
        public static bool Enabled;
        public static double Bots,World,Hud,Render,Springs,Motion,Skin,Occlusion;
        public static long Begin()=>Enabled?Stopwatch.GetTimestamp():0;
        public static void End(long start,ref double total){if(start!=0)total+=(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;}
    }
}

