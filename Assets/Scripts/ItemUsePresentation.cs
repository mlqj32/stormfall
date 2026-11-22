using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    // Presentation reads gameplay state; only successful gameplay completion emits success cues.
    [DefaultExecutionOrder(150)]
    public sealed class ItemUsePresentation : MonoBehaviour
    {
        PlayerAgent owner;Transform view,world,left,right,leftSleeve,rightSleeve,viewPin,worldPin;Transform[] viewItems,worldItems;
        Renderer[][] worldRenderers;ParticleSystem particles;AudioSource channel;LineRenderer chargeArc;
        Material medical,medicalMark,battery,glove,lightMaterial;int previous=-1;float effectClock,successTime;bool soundPaused,pinPlayed;Color successColor;
        public int ActiveKind {get;private set;}=-1;
        public bool ViewVisible=>view&&view.gameObject.activeSelf;
        public bool WorldVisible=>world&&world.gameObject.activeSelf;
        public bool ChannelPlaying=>channel&&channel.isPlaying;
        public int SuccessfulUses {get;private set;}
        public void Initialize(PlayerAgent player)
        {
            owner=player;var w=IslandWorld.I;
            medical=w.Mat("Field medical white",new Color(.86f,.9f,.86f),0,.3f);
            medicalMark=w.Mat("Medical red marking",new Color(.65f,.045f,.035f),0,.25f);
            battery=w.Mat("Charge cyan",new Color(.04f,.55f,.69f),.45f,.5f);
            glove=w.Mat("Equipment glove",new Color(.19f,.23f,.26f),.05f,.35f);
            lightMaterial=new Material(Shader.Find("Standard"));lightMaterial.color=new Color(.1f,.8f,1);lightMaterial.EnableKeyword("_EMISSION");lightMaterial.SetColor("_EmissionColor",new Color(.05f,1.1f,1.8f));
            view=new GameObject("First person equipment hands").transform;view.SetParent(StormGame.I.cam.transform,false);
            left=owner.Fist("Equipment left hand",view);right=owner.Fist("Equipment right hand",view);
            left.localScale=new Vector3(-1,1,1);
            foreach(var r in view.GetComponentsInChildren<Renderer>())r.sharedMaterial=glove;
            left.Find("Sleeve cuff").gameObject.SetActive(false);right.Find("Sleeve cuff").gameObject.SetActive(false);
            leftSleeve=Part(view,"Left connected sleeve",PrimitiveType.Capsule,Vector3.zero,Vector3.one,glove);rightSleeve=Part(view,"Right connected sleeve",PrimitiveType.Capsule,Vector3.zero,Vector3.one,glove);
            world=new GameObject("World equipment prop").transform;world.SetParent(owner.transform,false);
            viewItems=new Transform[3];worldItems=new Transform[3];worldRenderers=new Renderer[3][];
            for(int i=0;i<3;i++){viewItems[i]=BuildItem(view,i,out var vp);worldItems[i]=BuildItem(world,i,out var wp);if(i==2){viewPin=vp;worldPin=wp;}worldRenderers[i]=worldItems[i].GetComponentsInChildren<Renderer>(true);}
            foreach(var r in view.GetComponentsInChildren<Renderer>(true)){r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;}
            channel=gameObject.AddComponent<AudioSource>();channel.loop=true;channel.playOnAwake=false;channel.spatialBlend=0;channel.volume=.36f;
            particles=new GameObject("Treatment energy motes").AddComponent<ParticleSystem>();particles.transform.SetParent(transform,false);
            var main=particles.main;main.playOnAwake=false;main.loop=true;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=100;main.startLifetime=.35f;main.startSize=.02f;main.startSpeed=.1f;
            var emission=particles.emission;emission.enabled=false;var shape=particles.shape;shape.enabled=false;
            var colors=particles.colorOverLifetime;colors.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(.85f,0),new GradientAlphaKey(0,1)});colors.color=gradient;
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial=StormFX.I.additive;particles.Play();
            chargeArc=new GameObject("Shield charging circuit").AddComponent<LineRenderer>();chargeArc.transform.SetParent(transform,false);chargeArc.sharedMaterial=StormFX.I.additive;chargeArc.positionCount=49;chargeArc.widthMultiplier=.012f;chargeArc.enabled=false;
            Hide();
        }
        static Transform Part(Transform parent,string name,PrimitiveType shape,Vector3 at,Vector3 size,Material material)=>Combatant.MeshPart(name,shape,at,size,material,parent);
        Transform BuildItem(Transform parent,int kind,out Transform pin)
        {
            var w=IslandWorld.I;var root=new GameObject(kind==0?"Field dressing":kind==1?"Shield power cell":"Held fragmentation grenade").transform;root.SetParent(parent,false);pin=null;
            if(kind==0)
            {
                Part(root,"Medical pouch",PrimitiveType.Cube,Vector3.zero,new Vector3(.17f,.13f,.065f),medical);
                Part(root,"Medical cross horizontal",PrimitiveType.Cube,new Vector3(0,.004f,-.035f),new Vector3(.095f,.025f,.009f),medicalMark);
                Part(root,"Medical cross vertical",PrimitiveType.Cube,new Vector3(0,.004f,-.035f),new Vector3(.025f,.088f,.01f),medicalMark);
                var roll=Part(root,"Bandage roll",PrimitiveType.Cylinder,new Vector3(-.115f,.005f,0),new Vector3(.073f,.065f,.073f),medical);roll.localRotation=Quaternion.Euler(0,0,90);
                Part(root,"Loose dressing strip",PrimitiveType.Cube,new Vector3(-.105f,-.065f,-.015f),new Vector3(.065f,.12f,.012f),medical);
            }
            else if(kind==1)
            {
                Part(root,"Battery body",PrimitiveType.Cylinder,Vector3.zero,new Vector3(.11f,.105f,.11f),battery);
                for(int s=-1;s<=1;s+=2)Part(root,"Battery end cap",PrimitiveType.Cylinder,Vector3.up*(s*.105f),new Vector3(.125f,.016f,.125f),w.metal);
                for(int i=0;i<4;i++)Part(root,"Charge indicator",PrimitiveType.Cube,new Vector3(0,-.055f+i*.037f,-.056f),new Vector3(.063f,.018f,.008f),lightMaterial);
            }
            else pin=GrenadeModel(root,true);
            root.gameObject.SetActive(false);return root;
        }
        internal static Transform GrenadeModel(Transform root,bool held)
        {
            var w=IslandWorld.I;Part(root,"Grenade body",PrimitiveType.Capsule,Vector3.zero,new Vector3(.12f,.095f,.12f),w.metal);
            for(int i=0;i<4;i++)Part(root,"Fragmentation band",PrimitiveType.Cylinder,new Vector3(0,-.05f+i*.033f,0),new Vector3(.128f,.006f,.128f),w.dark);
            if(!held)return null;
            Part(root,"Safety lever",PrimitiveType.Cube,new Vector3(.04f,.095f,0),new Vector3(.025f,.095f,.035f),w.gold);
            var pin=new GameObject("Safety pin ring").transform;pin.SetParent(root,false);pin.localPosition=new Vector3(-.055f,.1f,0);
            var line=pin.gameObject.AddComponent<LineRenderer>();line.useWorldSpace=false;line.loop=true;line.positionCount=24;line.widthMultiplier=.006f;line.sharedMaterial=w.metal;
            for(int i=0;i<24;i++){float angle=i*Mathf.PI/12;line.SetPosition(i,new Vector3(Mathf.Cos(angle)*.026f,Mathf.Sin(angle)*.026f,0));}
            return pin;
        }
        bool Valid=>owner&&!owner.dead&&StormGame.I.InMatch&&owner.deployment==DeploymentStage.Landed&&!owner.water.swimming&&!owner.vehicle&&!owner.Vaulting;
        static void Sleeve(Transform sleeve,Vector3 start,Vector3 hand)
        {Vector3 end=hand+new Vector3(0,-.045f,-.025f),delta=end-start;sleeve.localPosition=(start+end)*.5f;sleeve.localRotation=Quaternion.FromToRotation(Vector3.up,delta.normalized);sleeve.localScale=new Vector3(.135f,delta.magnitude*.5f,.135f);}
        public void Complete(bool shield,float restored)
        {
            SuccessfulUses++;successColor=shield?new Color(.1f,.8f,1):new Color(.2f,1,.45f);successTime=.65f;
            channel.Stop();particles.Clear();StormFX.I.ItemCue(shield?1:0);
            StormFX.I.RingAt(owner.transform.position+Vector3.up*.12f,shield?1.8f:1.1f,successColor,.65f);
            StormGame.I.Toast((shield?"护盾恢复 +":"生命恢复 +")+Mathf.RoundToInt(restored));
        }
        public void Cancel(){Hide();successTime=0;}
        void Hide()
        {
            if(view)view.gameObject.SetActive(false);if(world)world.gameObject.SetActive(false);if(chargeArc)chargeArc.enabled=false;
            if(channel)channel.Stop();if(particles)particles.Clear();ActiveKind=previous=-1;soundPaused=false;pinPlayed=false;
        }
        void LateUpdate()
        {
            if(!owner)return;
            if(!Valid){Hide();successTime=0;return;}
            if(StormGame.I.paused){if(channel.isPlaying){channel.Pause();soundPaused=true;}particles.Pause();return;}
            if(soundPaused){channel.UnPause();soundPaused=false;}if(particles.isPaused)particles.Play();successTime=Mathf.Max(0,successTime-Time.deltaTime);
            int kind=owner.GrenadeAnimating?2:owner.useRemaining>0?(owner.UsingShield?1:0):-1;
            if(kind<0){if(previous>=0)Hide();return;}
            ActiveKind=kind;owner.HideHeldWeapons();
            float progress=kind==2?owner.GrenadeProgress:owner.UseFraction;
            for(int set=0;set<2;set++)foreach(Transform part in (set==0?viewItems:worldItems)[0])
                if(part.name=="Medical pouch"||part.name.StartsWith("Medical cross"))part.gameObject.SetActive(!owner.UsingBandage);
            if(previous!=kind){channel.Stop();particles.Clear();effectClock=0;pinPlayed=false;if(kind<2){channel.clip=StormFX.I.TreatmentLoop(kind==1);channel.Play();}}
            previous=kind;bool first=!owner.thirdPerson;
            view.gameObject.SetActive(first);world.gameObject.SetActive(true);
            owner.CharacterRig.EquipmentPose(kind,progress);
            world.SetPositionAndRotation(owner.CharacterRig.RightHand.position,owner.transform.rotation);
            world.position+=owner.transform.forward*.045f;
            float enter=Mathf.SmoothStep(0,1,Mathf.Clamp01(progress*10));view.localPosition=Vector3.down*(.24f*(1-enter));
            float wrap=Mathf.Sin(progress*Mathf.PI*12),pull=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,.28f,progress)),toss=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.32f,.54f,progress));
            right.localPosition=kind==2?Vector3.Lerp(new Vector3(.22f,-.19f,.36f),new Vector3(.10f,-.08f,.69f),toss):new Vector3(.12f,-.27f,.52f);
            left.localPosition=kind==2?new Vector3(.12f-.33f*pull,-.19f,.52f):new Vector3(-.13f+wrap*(kind==0?.025f:0),-.25f,.53f);
            right.localRotation=Quaternion.Euler(-15,0,-25);left.localRotation=Quaternion.Euler(-10,0,60);
            Sleeve(leftSleeve,new Vector3(-.32f,-.72f,.18f),left.localPosition);Sleeve(rightSleeve,new Vector3(.32f,-.72f,.18f),right.localPosition);
            for(int i=0;i<3;i++)
            {
                bool held=i==kind&&!(kind==2&&owner.GrenadeReleased);viewItems[i].gameObject.SetActive(held);worldItems[i].gameObject.SetActive(held);
                viewItems[i].localPosition=right.localPosition+new Vector3(-.025f,.08f,.04f);viewItems[i].localRotation=Quaternion.Euler(0,-12,kind==0?wrap*8:8);
                foreach(var r in worldRenderers[i])r.shadowCastingMode=first?ShadowCastingMode.ShadowsOnly:ShadowCastingMode.On;
            }
            if(kind==2)
            {
                viewPin.localPosition=worldPin.localPosition=new Vector3(-.055f,.1f,0);
                // Once pulled free, the ring follows the gripping hand rather than floating beside it.
                if(pull>.01f){viewPin.position=Vector3.Lerp(viewPin.position,left.position+view.TransformVector(new Vector3(.025f,.07f,.015f)),pull);worldPin.position=Vector3.Lerp(worldPin.position,owner.CharacterRig.LeftHand.position+owner.transform.forward*.035f,pull);}
                viewPin.gameObject.SetActive(progress<.35f);worldPin.gameObject.SetActive(progress<.35f);
                if(progress>=.12f&&!pinPlayed){pinPlayed=true;StormFX.I.ItemCue(2);}
            }
            chargeArc.enabled=kind==1;
            Vector3 point=first?viewItems[kind].position:worldItems[kind].position;
            if(kind==1){Color color=new Color(.05f,.8f,1,.65f);chargeArc.startColor=chargeArc.endColor=color;for(int i=0;i<=48;i++){float angle=i*Mathf.PI*2/48;Vector3 circle=new Vector3(Mathf.Cos(angle)*.095f,Mathf.Sin(angle)*.095f,0);chargeArc.SetPosition(i,point+StormGame.I.cam.transform.rotation*circle);}}
            effectClock-=Time.deltaTime;
            if(kind<2&&effectClock<=0){effectClock=.09f;var ep=new ParticleSystem.EmitParams{position=point+Random.insideUnitSphere*.045f,velocity=Vector3.up*.12f,startColor=kind==1?new Color(.1f,.8f,1):new Color(.2f,1,.4f),startSize=kind==1?.024f:.018f,startLifetime=.3f};particles.Emit(ep,3);}
        }
        void OnGUI()
        {
            if(successTime<=0||!Valid)return;var old=GUI.color;Color color=successColor;color.a=successTime*.25f;GUI.color=color;
            GUI.DrawTexture(new Rect(0,Screen.height-7,Screen.width,7),Texture2D.whiteTexture);GUI.color=old;
        }
        void OnDisable(){Hide();successTime=0;}
        void OnDestroy(){if(view)Destroy(view.gameObject);if(medical)Destroy(medical);if(medicalMark)Destroy(medicalMark);if(battery)Destroy(battery);if(glove)Destroy(glove);if(lightMaterial)Destroy(lightMaterial);}
    }
}
