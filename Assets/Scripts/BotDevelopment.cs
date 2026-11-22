using UnityEngine;

namespace Stormfall
{
    public partial class BotAgent
    {
        public LandingStyle LandingPreference {get;private set;}
        public Vector3 PlannedLanding {get;private set;}
        float landedAt=-1;
        public void SetLandingPreference(LandingStyle style,Vector3 point)
        {LandingPreference=style;PlannedLanding=point;landedAt=-1;}

        // Outskirts operators spend their opening minutes equipping themselves. They
        // still see opponents, defend against nearby threats and return observed fire.
        // Damage, accuracy and the shrinking zone are identical for every personality.
        public bool Developing=>!StormGame.I.IsArena&&LandingPreference==LandingStyle.Outskirts&&landedAt>=0&&Time.time-landedAt<180&&
            (Time.time-landedAt<90||!HasWeapon||vestLevel==0||helmetLevel==0||medkits==0);
        bool WillInitiate(Combatant other)
        {
            if(!Developing)return true;
            return Time.time-lastHitTime<8||(other.transform.position-transform.position).sqrMagnitude<38*38;
        }
    }
}
