using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using Random=UnityEngine.Random;

namespace Stormfall
{
    // Opt-in player executable tests: production firing methods, actual actor hitboxes and physics.
    public sealed class CombatBalanceValidation : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            if(!Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-balance-test"))return;
            var g=StormGame.I;g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;
            g.gameObject.AddComponent<CombatBalanceValidation>();
        }
        const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        readonly List<string> lines=new List<string>();int failures,checks,errors;
        StormGame g;BotAgent bot;PlayerAgent victim;
        static void Set(object o,string n,object v)=>o.GetType().GetField(n,Private).SetValue(o,v);
        static object Get(object o,string n)=>o.GetType().GetField(n,Private).GetValue(o);
        static object Call(object o,string n,params object[] args)=>o.GetType().GetMethod(n,Private).Invoke(o,args);
        void Check(bool ok,string name){checks++;if(!ok)failures++;Log((ok?"PASS ":"FAIL ")+name);}
        void Log(string s){lines.Add(s);Debug.Log(s);}
        void Error(string s,string stack,LogType t){if(t==LogType.Exception||t==LogType.Error){errors++;lines.Add(s+" "+stack);}}
        void Position(float distance)
        {
            bot.Teleport(new Vector3(0,600.1f,0));bot.transform.rotation=Quaternion.identity;bot.deployment=DeploymentStage.Landed;
            victim.Teleport(new Vector3(0,600.1f,distance));victim.deployment=DeploymentStage.Landed;victim.health=10000;victim.armor=0;
            victim.velocity=bot.velocity=Vector3.zero;bot.target=victim;Physics.SyncTransforms();
        }
        void Ready()
        {
            Set(bot,"aimTarget",victim);Set(bot,"aimPoint",victim.transform.position+Vector3.up*1.15f);
            Set(bot,"aimReady",0f);Set(bot,"shot",0f);Set(bot,"reloadUntil",0f);Set(bot,"ammo",30);
        }
        float Samples(int weapon,float distance,int difficulty,int count,bool moving=false)
        {
            bot.AcquireWeapon(weapon);g.difficulty=difficulty;Position(distance);Set(bot,"burstLeft",0);Random.InitState(5000+weapon);
            if(moving)victim.velocity=Vector3.right*7;
            int hits=0;float damage=0;
            for(int i=0;i<count;i++)
            {
                Ready();victim.health=10000;Call(bot,"Shoot");float dealt=10000-victim.health;damage+=dealt;if(dealt>0)hits++;
            }
            Log("RAYS weapon="+weapon+" distance="+distance+" difficulty="+difficulty+" moving="+moving+" shots="+count+" hits="+hits+" meanDamage="+(damage/count).ToString("F3"));
            return damage/count;
        }
        IEnumerator Start()
        {
            Application.logMessageReceived+=Error;g=StormGame.I;
            yield return null;g.StartMatch(false,71209);g.enabled=false;g.flight.enabled=false;g.state=MatchState.Playing;g.elapsed=30;
            Vector3 route=g.flight.routeStart;AirborneDeployment.GenerateRoute(71209,out var expected,out _);
            Check(Vector3.Distance(route,expected)<.001f,"actual match initializes seeded random flight");
            var headings=new HashSet<int>();float minLand=1;
            for(int seed=1;seed<=300;seed++)
            {
                AirborneDeployment.GenerateRoute(seed,out var a,out var b);AirborneDeployment.GenerateRoute(seed,out var again,out _);
                bool valid=Vector3.Distance(a,again)<.001f&&Mathf.Abs(Vector3.Distance(a,b)-6600)<.1f&&Mathf.Abs(a.y-1150)<.01f;
                int land=0;for(int i=0;i<41;i++){var p=Vector3.Lerp(a,b,i/40f);if(IslandWorld.Height(p.x,p.z)>3)land++;}
                minLand=Mathf.Min(minLand,land/41f);valid&=land>=26;
                Check(valid,"route seed="+seed+" reproducible / 6.6 km / substantial land samples="+land);
                headings.Add(Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(b.x-a.x,b.z-a.z)*Mathf.Rad2Deg,360)/10));
            }
            Check(headings.Count>=32,"random flights cover heading bins="+headings.Count+" minimumLand="+minLand.ToString("F2"));
            AirborneDeployment.GenerateRoute(71210,out var next,out _);Check(Vector3.Distance(route,next)>100,"next seed changes flight");
            // Exercise the actual randomized flight with all 100 participants, not only route math.
            foreach(var a in g.actors)if(a is BotAgent b)b.enabled=false;else if(a is PlayerAgent p)p.enabled=false;
            g.flight.enabled=true;Time.timeScale=12;float flightDeadline=Time.time+340;
            while(Time.time<flightDeadline&&(g.flight.staging||g.flight.clock<9))yield return null;
            Check(g.flight.Aboard==100&&g.flight.Jump(g.player),"all 100 board new route; player can jump");
            while(Time.time<flightDeadline&&g.flight.landings<100)yield return null;
            Check(g.flight.jumps==100&&g.flight.landings==100,"random route completes 100 real jumps and landings jumps="+g.flight.jumps+" landed="+g.flight.landings);
            g.flight.enabled=false;Time.timeScale=1;
            foreach(var a in g.actors)
            {
                a.Teleport(new Vector3(500+g.actors.IndexOf(a)*4,700,500));
                if(a is BotAgent b){b.enabled=false;if(!bot)bot=b;}
                if(a is PlayerAgent p)p.enabled=false;
            }
            victim=g.player;g.zoneRadius=g.nextRadius=10000;g.zoneCenter=g.nextCenter=Vector2.zero;
            var floor=new GameObject("Balance fixture floor");floor.transform.position=new Vector3(0,599.9f,0);floor.AddComponent<BoxCollider>().size=new Vector3(400,.2f,1700);
            foreach(var w in Weapon.All)
            {
                Check(w.DamageAtDistance(0)==w.damage&&w.DamageAtDistance(w.range+1)==0,"full near damage / hard range "+w.name);
                float previous=w.damage;bool monotonic=true;for(int d=0;d<=w.range;d++){float damage=w.DamageAtDistance(d);monotonic&=damage<=previous+.001f&&damage>0;previous=damage;}
                Check(monotonic,"monotonic bounded falloff "+w.name);
            }
            bot.AcquireWeapon(0);g.difficulty=1;Position(50);
            Check((bool)Call(bot,"CanAcquire",victim),"front target visible");
            bot.transform.rotation=Quaternion.Euler(0,180,0);Check(!(bool)Call(bot,"CanAcquire",victim),"unseen rear target not acquired");
            Position(5);bot.transform.rotation=Quaternion.Euler(0,180,0);Check((bool)Call(bot,"CanAcquire",victim),"nearby rear awareness");
            for(int w=0;w<4;w++)for(int difficulty=0;difficulty<3;difficulty++)
            {
                bot.AcquireWeapon(w);g.difficulty=difficulty;float cap=bot.EngagementRange;
                Position(cap-1);Check(bot.Visible(victim),"inside engagement cap weapon="+w+" difficulty="+difficulty);
                Position(cap+1);Ready();int ammo=(int)Get(bot,"ammo");Call(bot,"Shoot");Check(!bot.Visible(victim)&&(int)Get(bot,"ammo")==ammo,"outside cap cannot fire weapon="+w+" difficulty="+difficulty);
            }
            bot.AcquireWeapon(0);g.difficulty=1;Position(200);Ready();bot.health=100;bot.armor=0;bot.Damage(1,victim);Call(bot,"Decide");
            Check(bot.Intent==BotIntent.Evade&&!bot.target,"healthy armed AI seeks safety under fire beyond engagement range");
            bot.lastAttacker=null;bot.lastHitTime=-100;
            bot.AcquireWeapon(0);g.difficulty=1;Position(20);Set(bot,"aimTarget",null);Set(bot,"shot",0f);Set(bot,"reloadUntil",0f);Set(bot,"ammo",30);
            Call(bot,"TrackAim",true,.016f);float ready=(float)Get(bot,"aimReady");Call(bot,"Shoot");
            Check((int)Get(bot,"ammo")==30&&ready-Time.time>=.58f,"new target reaction prevents instant fire");
            yield return new WaitForSeconds(.85f);Call(bot,"TrackAim",true,.016f);Call(bot,"Shoot");Check((int)Get(bot,"ammo")==29,"fires after reaction time");
            Ready();bot.transform.rotation=Quaternion.Euler(0,90,0);Call(bot,"Shoot");Check((int)Get(bot,"ammo")==30,"no sideways instant aim shot");bot.transform.rotation=Quaternion.identity;
            var wall=new GameObject("Opaque cover");wall.transform.position=new Vector3(0,602,10);wall.AddComponent<BoxCollider>().size=new Vector3(8,4,.3f);Physics.SyncTransforms();
            Ready();Call(bot,"Shoot");Check(!bot.Visible(victim)&&(int)Get(bot,"ammo")==30,"solid cover blocks vision and shots");
            Call(bot,"TrackAim",false,.016f);wall.SetActive(false);Physics.SyncTransforms();Call(bot,"TrackAim",true,.016f);Check((float)Get(bot,"aimReady")>Time.time+.58f,"reacquisition after cover needs fresh reaction");
            Ready();Set(bot,"ammo",0);bot.reserve=7;Call(bot,"Shoot");Check(bot.reserve==0&&(int)Get(bot,"ammo")==7&&(float)Get(bot,"reloadUntil")>Time.time+1,"finite reserve reload");Call(bot,"Shoot");Check((int)Get(bot,"ammo")==7,"cannot shoot during reload");
            Ready();Set(bot,"burstLeft",1);Call(bot,"Shoot");Check((float)Get(bot,"shot")-Time.time>.6f,"automatic burst has recovery interval");
            Position(20);Ready();Set(bot,"observedAim",victim.transform.position+Vector3.up*1.15f);Set(bot,"nextAimSample",Time.time+.18f);Vector3 oldAim=(Vector3)Get(bot,"aimPoint");victim.Teleport(victim.transform.position+Vector3.right*5);Call(bot,"TrackAim",true,.016f);Check(Vector3.Distance(oldAim,(Vector3)Get(bot,"aimPoint"))<.01f,"aim does not track unobserved movement instantaneously");
            for(int w=0;w<4;w++)
            {
                float near=Samples(w,10,1,400);float far=Samples(w,Weapon.All[w].botRange-1,1,400);
                Check(near>0&&far<near*.5f,"actual long range hit damage below half close range weapon="+w);
                float outside=Samples(w,Weapon.All[w].botRange+5,2,40);Check(outside==0,"no aimed fire outside cap weapon="+w);
            }
            float easy=Samples(0,35,0,400),normal=Samples(0,35,1,400),hard=Samples(0,35,2,400);
            Check(easy<normal&&normal<hard,"difficulty orders empirical damage easy < normal < hard");
            float movingDamage=Samples(0,35,1,400,true);Check(movingDamage<normal,"moving target reduces empirical hits");
            victim.isPlayer=false;float botVictim=Samples(0,20,1,200);victim.isPlayer=true;float playerVictim=Samples(0,20,1,200);
            Check(Mathf.Abs(botVictim-playerVictim)<.001f,"same rays deal identical damage to player and AI");
            float shotgun=Samples(3,5,1,100);Check(shotgun>Weapon.All[3].damage*2,"shotgun fires multiple effective pellets");
            // Player's production firing path observes the same damage falloff, without AI difficulty scaling.
            bot.Teleport(new Vector3(0,600.1f,100));victim.Teleport(new Vector3(0,600.1f,0));bot.health=10000;bot.armor=0;bot.lastHitTime=-100;
            victim.weaponIndex=0;victim.owned[0]=true;victim.magazines[0]=30;victim.handsSelected=false;victim.aiming=true;victim.upgrade=0;
            g.cam.transform.SetPositionAndRotation(new Vector3(0,601.25f,1),Quaternion.identity);Physics.SyncTransforms();Set(victim,"fireTime",0f);Random.InitState(10);
            Check(victim.TryFire()&&Mathf.Abs(10000-bot.health-Weapon.All[0].DamageAtDistance(99))<.1f,"player actual AR ray respects current full-damage range at 99 m");
            // Real per-frame bot loop: reaction and bursts over a sustained duel, with ample ammo and fixed target.
            Position(30);bot.AcquireWeapon(0);g.difficulty=1;Set(bot,"aimTarget",null);Set(bot,"shot",0f);Set(bot,"reloadUntil",0f);Set(bot,"think",9999f);Set(bot,"initialized",true);Set(bot,"destination",bot.transform.position);Set(bot,"previous",bot.transform.position);Set(bot,"ammo",100);bot.reserve=0;bot.health=10000;bot.lastAttacker=null;
            bot.enabled=true;yield return new WaitForSeconds(.3f);Check((int)Get(bot,"ammo")==100,"live Update respects acquisition delay");
            yield return new WaitForSeconds(5.7f);bot.enabled=false;int fired=100-(int)Get(bot,"ammo");Check(fired>=5&&fired<=24,"live Update burst cadence over 6 s rounds="+fired);
            var voices=(AudioSource[])Get(StormFX.I,"audioPool");StormFX.I.Gun(0,victim.Eye+Vector3.forward*100,false);
            int gunIndex=-1;for(int i=0;i<16;i++)if(voices[i].clip&&voices[i].clip.name.StartsWith("Weapon"))gunIndex=i;
            Check(gunIndex>=0&&voices[gunIndex].maxDistance==320,"gun voices carry audible distance beyond engagement cap");
            for(int i=0;i<80;i++)StormFX.I.Step(victim.Eye+Vector3.forward*3);
            bool intact=true;for(int i=0;i<16;i++)if(voices[i].clip&&!voices[i].clip.name.StartsWith("Weapon"))intact=false;
            Check(intact,"footsteps cannot replace reserved gun voices");
            string end="COMBAT_BALANCE_"+(failures==0&&errors==0?"PASS":"FAIL")+" map="+g.mapIndex+" checks="+checks+" failures="+failures+" errors="+errors;Log(end);
            string folder=Path.GetFullPath("Validation/CombatBalance/Map"+g.mapIndex);Directory.CreateDirectory(folder);File.WriteAllLines(Path.Combine(folder,"results.txt"),lines);
            Application.logMessageReceived-=Error;Application.Quit(failures==0&&errors==0?0:1);
        }
    }
}
