using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Stormfall
{
    // Opt-in executable regression test using real generated geometry and CharacterController physics.
    public class MovementValidation : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-movement-test")){
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null){StormGame.I.world.enabled=false;StormGame.I.world.GetComponent<NearGroundCover>().enabled=false;}
            StormGame.I.gameObject.AddComponent<MovementValidation>();}}
        readonly List<string> results=new List<string>();int failures,errors;string folder;
        void Check(bool ok,string name){results.Add((ok?"PASS ":"FAIL ")+name);Debug.Log(results[results.Count-1]);if(!ok)failures++;}
        void OnLog(string m,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;results.Add("ERROR "+m+" "+stack);}}
        void Place(PlayerAgent p,Vector3 position,Vector3 forward){p.Teleport(position);p.transform.rotation=Quaternion.LookRotation(forward);p.yaw=p.transform.eulerAngles.y;p.pitch=0;Physics.SyncTransforms();for(int i=0;i<8;i++)p.motor.Move(Vector3.down*.04f);Physics.SyncTransforms();}
        void Walk(PlayerAgent p,Vector3 target){for(int i=0;i<700;i++){Vector3 delta=target-p.transform.position;delta.y=0;if(delta.magnitude<.04f)break;p.motor.Move(Vector3.ClampMagnitude(delta,.045f)+Vector3.down*.04f);}Physics.SyncTransforms();}
        void FinishVault(PlayerAgent p){var tick=typeof(PlayerAgent).GetMethod("TickWindowVault",BindingFlags.Instance|BindingFlags.NonPublic);for(int i=0;i<40&&p.Vaulting;i++){tick.Invoke(p,new object[]{.02f});Physics.SyncTransforms();}}
        void ResetVault(PlayerAgent p){typeof(PlayerAgent).GetField("vaultCooldown",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(p,0f);}
        IEnumerator Start()
        {
            folder=Path.GetFullPath("Validation/MovementFix/Map"+StormGame.I.mapIndex);Directory.CreateDirectory(folder);Application.logMessageReceived+=OnLog;
            yield return null;var g=StormGame.I;g.StartMatch(false,81730);g.enabled=false;g.flight.enabled=false;var p=g.player;p.enabled=false;
            foreach(var a in g.actors)if(a is BotAgent bot)bot.enabled=false;
            Physics.SyncTransforms();
            Check(g.Alive==100&&g.flight.staging,"100 participants start on birth island");
            foreach(var a in g.actors)Check(Mathf.Abs(a.transform.position.y-g.flight.spawnIslandCenter.y)<.2f,"birth height "+a.callsign);
            for(int i=0;i<20;i++)p.StepSpawnIsland(Vector2.zero,false,false,.02f);
            Check(p.motor.isGrounded,"birth island flat mesh supports player");Vector3 start=p.transform.position;
            for(int i=0;i<100;i++)p.StepSpawnIsland(Vector2.up,false,false,.02f);
            Check(Vector3.Distance(start,p.transform.position)>9,"birth island walks over 9m in two seconds");
            float ground=p.transform.position.y;p.StepSpawnIsland(Vector2.zero,false,true,.02f);
            for(int i=0;i<12;i++)p.StepSpawnIsland(Vector2.zero,false,false,.02f);
            Check(p.transform.position.y>ground+.8f,"birth island jump lifts player");
            for(int i=0;i<70;i++)p.StepSpawnIsland(Vector2.zero,false,false,.02f);
            Check(p.motor.isGrounded&&Mathf.Abs(p.transform.position.y-ground)<.15f,"birth island jump lands on deck");
            var names=new HashSet<string>();for(int m=0;m<4;m++){var set=IslandWorld.DistrictNamesFor(m);Check(set.Length==25,"map "+m+" has 25 names");foreach(var n in set)Check(names.Add(n),"unique district "+n);}
            Check(string.Join("|",g.world.districtNames)==string.Join("|",IslandWorld.DistrictNamesFor(g.mapIndex)),"active world uses selected map names");
            // Keep other actors away from isolated traversal fixtures.
            foreach(var a in g.actors)if(a!=p)a.gameObject.SetActive(false);
            p.deployment=DeploymentStage.Landed;g.state=MatchState.Playing;p.thirdPerson=true;
            for(int style=0;style<6;style++)
            {
                var model=Architecture.Build(style,g.mapIndex);var root=new GameObject("Traversal fixture "+style);root.transform.position=new Vector3(0,2000,0);root.transform.rotation=Quaternion.Euler(0,style*37,0);
                root.AddComponent<BuildingTraversal>().windows=model.windows;
                foreach(var bounds in model.collision){var col=root.AddComponent<BoxCollider>();col.center=bounds.center;col.size=bounds.size;}
                var yard=new GameObject("Fixture ground");yard.transform.SetParent(root.transform,false);var yardCol=yard.AddComponent<BoxCollider>();yardCol.center=new Vector3(0,-.1f,0);yardCol.size=new Vector3(35,.2f,35);Physics.SyncTransforms();
                float width=style==3?21:style==2||style==5?17:13;int floors=style==2||style==5?3:style==1||style==4?2:1;
                for(int level=0;level<floors-1;level++)
                {
                    Place(p,root.transform.TransformPoint(new Vector3(-width/2+1,level*3.25f+.3f,-5.25f)),root.transform.forward);
                    Walk(p,root.transform.TransformPoint(new Vector3(-width/2+1,0,4.1f)));
                    Check(root.transform.InverseTransformPoint(p.transform.position).y>(level+1)*3.25f,"style "+style+" stairs up to floor "+(level+2));
                    Walk(p,root.transform.TransformPoint(new Vector3(-width/2+3,0,4.1f)));
                    Check(root.transform.InverseTransformPoint(p.transform.position).x> -width/2+2.8f,"style "+style+" landing exits into room "+(level+2));
                    Walk(p,root.transform.TransformPoint(new Vector3(-width/2+1,0,4.1f)));Walk(p,root.transform.TransformPoint(new Vector3(-width/2+1,0,-5.25f)));
                    Check(root.transform.InverseTransformPoint(p.transform.position).y<level*3.25f+.6f,"style "+style+" stairs descend from floor "+(level+2));
                }
                for(int level=0;level<Mathf.Min(2,floors);level++)
                {
                    WindowOpening window=Array.Find(model.windows,w=>w.outward.x>.9f&&w.sill.z< -3&&Mathf.Abs(w.sill.y-(level*3.25f+1.05f))<.01f);
                    Vector3 sill=root.transform.TransformPoint(window.sill),normal=root.transform.TransformDirection(window.outward);
                    Place(p,sill-normal*.95f-Vector3.up*.75f,normal);ResetVault(p);bool began=p.TryWindowVault();Check(began,"style "+style+" floor "+(level+1)+" window exit starts");FinishVault(p);
                    Check(began&&Vector3.Dot(p.transform.position-sill,normal)>.8f&&p.motor.enabled,"style "+style+" floor "+(level+1)+" window exit reaches outside");
                    if(level==0){Place(p,sill+normal*.95f-Vector3.up*.8f,-normal);ResetVault(p);began=p.TryWindowVault();Check(began,"style "+style+" window entry starts");FinishVault(p);Check(began&&Vector3.Dot(p.transform.position-sill,normal)< -.8f,"style "+style+" window entry reaches room");
                        var block=GameObject.CreatePrimitive(PrimitiveType.Cube);block.transform.position=sill+normal*.95f;block.transform.localScale=new Vector3(1.8f,3,1.8f);Place(p,sill-normal*.95f-Vector3.up*.75f,normal);ResetVault(p);Check(!p.TryWindowVault(),"style "+style+" blocked landing rejects vault");block.SetActive(false);Destroy(block);}
                }
                Destroy(root);foreach(var mesh in model.near)if(mesh)Destroy(mesh);foreach(var mesh in model.far)if(mesh)Destroy(mesh);yield return null;
            }
            Place(p,new Vector3(0,2200,0),Vector3.forward);Vector3 eye=p.transform.position+Vector3.up*1.66f,offset=new Vector3(.75f,.25f,-3.5f);
            Check(Mathf.Abs(p.ThirdPersonDistance(eye,offset)-offset.magnitude)<.01f,"camera ignores own collider");
            var other=g.actors[1];other.gameObject.SetActive(true);other.Teleport(p.transform.position+offset.normalized);Physics.SyncTransforms();
            Check(Mathf.Abs(p.ThirdPersonDistance(eye,offset)-offset.magnitude)<.01f,"nearby character cannot collapse third-person camera");other.gameObject.SetActive(false);
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.transform.position=eye+offset.normalized*2;wall.transform.localScale=new Vector3(5,5,.2f);Physics.SyncTransforms();float blocked=p.ThirdPersonDistance(eye,offset);
            Check(blocked>1&&blocked<2,"solid wall retracts camera before collision");Destroy(wall);yield return null;
            Check(Mathf.Abs(p.ThirdPersonDistance(eye,offset)-offset.magnitude)<.01f,"clear camera path restores full distance");
            p.aiming=true;p.weaponIndex=2;g.cam.fieldOfView=78;var late=typeof(PlayerAgent).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic);
            for(int i=0;i<60;i++){late.Invoke(p,null);yield return null;}
            Check(g.cam.fieldOfView>=64.9f&&p.thirdPerson,"third-person sniper aim does not magnify player with 28-degree FOV");
            Application.logMessageReceived-=OnLog;string summary="MOVEMENT_TEST_"+(failures==0&&errors==0?"PASS":"FAIL")+" checks="+results.Count+" failures="+failures+" errors="+errors;
            results.Add(summary);File.WriteAllLines(Path.Combine(folder,"results.txt"),results);Debug.Log(summary);Application.Quit(failures==0&&errors==0?0:1);
        }
    }
}

