using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    public class Combatant : MonoBehaviour
    {
        static readonly string[] FemaleModelPaths=CharacterRoster.Paths;
        public string callsign;
        public float health=100,armor=60;
        public int vestLevel,helmetLevel;
        public bool hasNightVision;
        public float vestDurability,helmetDurability;
        public bool CanEquipProtection(LootKind kind,float remaining=-1)
        {
            if(!EquipmentRules.IsProtection(kind))return false;
            bool helmet=EquipmentRules.IsHelmet(kind);int level=EquipmentRules.Level(kind);
            float durability=remaining<0?EquipmentRules.MaxDurability(helmet,level):Mathf.Clamp(remaining,0,EquipmentRules.MaxDurability(helmet,level));
            int current=helmet?helmetLevel:vestLevel;float old=helmet?helmetDurability:vestDurability;
            return durability>0&&(old<=0||level>current&&durability*EquipmentRules.Reduction(level)>old*EquipmentRules.Reduction(current)||level==current&&durability>old+.01f);
        }
        public bool EquipProtection(LootKind kind,float remaining=-1)
        {
            if(!CanEquipProtection(kind,remaining))return false;
            bool helmet=EquipmentRules.IsHelmet(kind);int level=EquipmentRules.Level(kind);
            int oldLevel=helmet?helmetLevel:vestLevel;float old=helmet?helmetDurability:vestDurability;
            if(oldLevel>0&&old>0)DropProtection(helmet,oldLevel,old);
            float durability=remaining<0?EquipmentRules.MaxDurability(helmet,level):Mathf.Clamp(remaining,0,EquipmentRules.MaxDurability(helmet,level));
            if(helmet){helmetLevel=level;helmetDurability=durability;}else{vestLevel=level;vestDurability=durability;}
            return true;
        }
        void DropProtection(bool helmet,int level,float durability)
        {
            var item=StormGame.I.SpawnLoot(transform.position+Vector3.up*.15f+transform.right*(helmet?-.65f:.65f),EquipmentRules.ProtectionLoot(helmet,level));item.durability=durability;
        }
        public virtual void DropEquipment()
        {
            if(hasNightVision){StormGame.I.SpawnLoot(transform.position+Vector3.up*.15f,LootKind.NightVision);hasNightVision=false;}
            if(vestLevel>0&&vestDurability>0)DropProtection(false,vestLevel,vestDurability);
            if(helmetLevel>0&&helmetDurability>0)DropProtection(true,helmetLevel,helmetDurability);
            vestLevel=helmetLevel=0;vestDurability=helmetDurability=0;
        }
        public int team=-1;public float protectedUntil;
        public bool isPlayer,dead; public DeploymentStage deployment=DeploymentStage.Aboard;
        public int kills;public MeleeCombat melee;public WaterMotion water;
        public CharacterController motor;
        public SphereCollider headHitbox;
        public Transform visual,head,leftLeg,rightLeg,leftArm,rightArm,gun;
        public FemaleCharacterRig CharacterRig {get;private set;}
        public int FemaleModelIndex {get;private set;}
        public int modelIndexOverride=-1;
        bool femaleModel;
        Behaviour[] secondaryMotion;float poseTime,detailClock;bool detailedMotion=true;
        public bool UsesFemaleModel=>femaleModel;
        float headAnchorOffset=.05f;
        public Vector3 velocity,lastAttackerPosition;
        public Combatant lastAttacker;
        public float lastHitTime=-100;
        public Vector3 Eye {get{return head?head.position+transform.up*headAnchorOffset:transform.position+Vector3.up*1.52f;}}
        public virtual void Setup(bool player,string name)
        {
            isPlayer=player;callsign=name;gameObject.name=name;
            motor=gameObject.AddComponent<CharacterController>();motor.height=1.8f;motor.radius=.34f;motor.center=new Vector3(0,.9f,0);motor.stepOffset=.35f;motor.slopeLimit=48;motor.skinWidth=.04f;
            BuildSoldier();melee=gameObject.AddComponent<MeleeCombat>();melee.owner=this;water=gameObject.AddComponent<WaterMotion>();water.owner=this;
            var hitbox=new GameObject("Head hitbox");hitbox.transform.SetParent(transform,false);hitbox.transform.position=head?head.position+transform.up*headAnchorOffset:transform.position+Vector3.up*1.68f;headHitbox=hitbox.AddComponent<SphereCollider>();headHitbox.radius=.235f;headHitbox.isTrigger=true;
        }
        public virtual void Damage(float amount,Combatant source,bool headshot=false,bool storm=false,string cause=null)
        {
            if(NetworkSession.Replica)return;
            if(dead||amount<=0||deployment==DeploymentStage.Aboard||StormGame.I.Friendly(this,source)||StormGame.I.IsArena&&Time.time<protectedUntil)return;float oldArmor=armor;
            if(!storm)
            {
                if(headshot){amount=EquipmentRules.Protect(amount,helmetLevel,ref helmetDurability);if(helmetDurability<=0)helmetLevel=0;}
                else {amount=EquipmentRules.Protect(amount,vestLevel,ref vestDurability);if(vestDurability<=0)vestLevel=0;}
                amount=Rules.DamageAfterArmor(amount,ref armor);
            }
            health-=amount;lastHitTime=Time.time;
            if(source){lastAttacker=source;lastAttackerPosition=source.transform.position;}
            if(oldArmor>0&&armor<=0&&!storm)StormFX.I.ShieldBreak(Eye);
            if(isPlayer&&NetworkSession.IsLocal(this)){var p=(PlayerAgent)this;p.hurt=1;if(source){StormGame.I.damageDirection=(source.transform.position-transform.position).normalized;StormGame.I.RegisterThreat(source.transform.position,false);}}
            if(health<=0){health=0;dead=true;var car=RoverVehicle.RiddenBy(this);if(car)car.DetachOccupant(this);if(motor)motor.enabled=false;if(headHitbox)headHitbox.enabled=false;var death=gameObject.AddComponent<DeathMotion>();death.Begin(this,source);StormGame.I.OnEliminated(this,source,headshot,storm?"电磁风暴":cause);if(!isPlayer)Destroy(gameObject,8);}
        }
        public void EquipVisual(int type)
        {
            var parent=gun.parent;Vector3 position=gun.localPosition,scale=gun.localScale;Quaternion rotation=gun.localRotation;
            Destroy(gun.gameObject);gun=MakeGun(parent,type);gun.localPosition=position;gun.localScale=scale;gun.localRotation=rotation;
        }
        static Mesh reflexRing;
        static Mesh ReflexRing()
        {
            if(reflexRing)return reflexRing;var mesh=new MeshDraft();Vector3 depth=Vector3.forward*.0325f;
            for(int i=0;i<64;i++)
            {
                float a=i*Mathf.PI*2/64,b=(i+1)*Mathf.PI*2/64;
                Vector3 u=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0),v=new Vector3(Mathf.Cos(b),Mathf.Sin(b),0);
                Vector3 outerA=u*.075f,outerB=v*.075f,innerA=u*.058f,innerB=v*.058f;
                mesh.Quad(outerA-depth,innerA-depth,innerB-depth,outerB-depth);
                mesh.Quad(outerB+depth,innerB+depth,innerA+depth,outerA+depth);
                mesh.Quad(outerA+depth,outerA-depth,outerB-depth,outerB+depth);
                mesh.Quad(innerA-depth,innerA+depth,innerB+depth,innerB-depth);
            }
            return reflexRing=mesh.Finish("Continuous red dot sight housing");
        }
        public static void ConfigureOptic(Transform root,Weapon weapon,Optic optic)
        {
            float builtIn=EquipmentRules.BuiltInZoom(weapon);bool magnified=builtIn>0||EquipmentRules.Zoom(optic)>1;
            foreach(Transform child in root)
                if(child.name=="Long range optic"||child.name=="Optic base"||child.name=="Optic bridge"||child.name=="Optic support")child.gameObject.SetActive(false);
            var tube=root.Find("Mounted magnified optic");
            if(magnified&&!tube){tube=MeshPart("Mounted magnified optic",PrimitiveType.Cylinder,new Vector3(0,.24f,.05f),new Vector3(.18f,.23f,.18f),IslandWorld.I.dark,root);tube.localRotation=Quaternion.Euler(90,0,0);}
            if(tube)tube.gameObject.SetActive(magnified);
            bool reflex=optic==Optic.RedDot||optic==Optic.Holographic;var frame=root.Find("Mounted reflex sight");
            if(reflex&&!frame)
            {
                frame=new GameObject("Mounted reflex sight").transform;frame.SetParent(root,false);
                float h=EquipmentRules.ReflexHeight(weapon);
                var red=new GameObject("Red dot housing").transform;red.SetParent(frame,false);
                var rim=new GameObject("Circular sight rim");rim.transform.SetParent(red,false);rim.transform.localPosition=new Vector3(0,h,.02f);
                rim.AddComponent<MeshFilter>().sharedMesh=ReflexRing();rim.AddComponent<MeshRenderer>().sharedMaterial=IslandWorld.I.dark;
                var holo=new GameObject("Holographic housing").transform;holo.SetParent(frame,false);
                foreach(int side in new[]{-1,1})MeshPart("Sight side",PrimitiveType.Cube,new Vector3(side*.084f,h,.02f),new Vector3(.018f,.137f,.075f),IslandWorld.I.dark,holo);
                foreach(int side in new[]{-1,1})MeshPart("Sight bridge",PrimitiveType.Cube,new Vector3(0,h+side*.068f,.02f),new Vector3(.18f,.018f,.075f),IslandWorld.I.dark,holo);
                float rail=weapon.category==WeaponClass.Pistol?.09f:weapon.loot==LootKind.DP28?.205f:weapon.loot==LootKind.M16A4||weapon.loot==LootKind.Thompson?.2775f:.14f;
                float mountTop=h-.06f;
                MeshPart("Sight mount",PrimitiveType.Cube,new Vector3(0,(rail+mountTop)*.5f,.02f),new Vector3(.1f,mountTop-rail+.01f,.12f),IslandWorld.I.metal,frame);
                var anchor=new GameObject("Sight center").transform;anchor.SetParent(frame,false);anchor.localPosition=new Vector3(0,h,.02f);
            }
            if(frame){frame.gameObject.SetActive(reflex);frame.Find("Red dot housing").gameObject.SetActive(optic==Optic.RedDot);frame.Find("Holographic housing").gameObject.SetActive(optic==Optic.Holographic);}

        }
        public void Teleport(Vector3 p){motor.enabled=false;transform.position=p;motor.enabled=!dead;}
        public void BuildSoldier()
        {
            if(TryBuildFemaleVroid())return;
            throw new MissingReferenceException("Stormfall requires a female VRM model for every Combatant; no female prefab was found in Resources/Stormfall/Characters.");
        }
        bool TryBuildFemaleVroid()
        {
            int modelIndex=isPlayer&&StormGame.I?StormGame.I.PlayerCharacterIndex:modelIndexOverride>=0?Mathf.Clamp(modelIndexOverride,0,FemaleModelPaths.Length-1):CharacterRoster.BotIndex(StormGame.I?StormGame.I.actors.Count:0,StormGame.I?StormGame.I.MatchSeed:0);
            if(NetworkSession.Active&&modelIndexOverride>=0)modelIndex=Mathf.Clamp(modelIndexOverride,0,FemaleModelPaths.Length-1);
            GameObject prefab=null;int chosen=modelIndex;
            for(int i=0;i<FemaleModelPaths.Length;i++)
            {
                chosen=(modelIndex+i)%FemaleModelPaths.Length;
                prefab=Resources.Load<GameObject>(FemaleModelPaths[chosen]);
                if(prefab)break;
            }
            if(!prefab)return false;FemaleModelIndex=chosen;
            var instance=Object.Instantiate(prefab,transform);instance.name="Anime female operator";visual=instance.transform;visual.localPosition=Vector3.zero;visual.localRotation=Quaternion.identity;
            float sourceHeight=0;
            foreach(var r in instance.GetComponentsInChildren<Renderer>(true))
                sourceHeight=Mathf.Max(sourceHeight,visual.InverseTransformPoint(r.bounds.max).y);
            var animator=instance.GetComponentInChildren<Animator>(true);
            var headBone=animator&&animator.avatar&&animator.avatar.isHuman?animator.GetBoneTransform(HumanBodyBones.Head):null;
            float headHeight=headBone?visual.InverseTransformPoint(headBone.position).y:0;
            // Hats, accessories and imported renderer bounds must not determine hitbox scale.
            visual.localScale=Vector3.one*(headHeight>.01f?1.58f/headHeight:sourceHeight>.1f?1.76f/sourceHeight:1);
            CharacterMeshBatch.Compact(visual);
            gameObject.AddComponent<CharacterRenderDetail>().Initialize(this);
            CharacterRig=new FemaleCharacterRig(this,instance.GetComponentInChildren<Animator>(true));
            CharacterSpringBatch.Register(this);
#if (UNITY_WEBGL && !UNITY_EDITOR) || STORM_COMPARE_WEB
            if(!isPlayer)WebCharacterSkinning.Attach(this);
#endif
            var springs=new List<Behaviour>();foreach(var behaviour in instance.GetComponentsInChildren<Behaviour>(true))if(behaviour.GetType().Name=="VRMSpringBone")springs.Add(behaviour);secondaryMotion=springs.ToArray();
            femaleModel=true;
            headAnchorOffset=.1f;
            // Do not attach the old armoured mannequin's floating boxes to a VRM body.
            gun=MakeGun(visual,0);gun.localScale=Vector3.one*.62f;
            CharacterRig.Airborne(DeploymentStage.Landed);
            return true;
        }
        public static Transform MeshPart(string name,PrimitiveType type,Vector3 p,Vector3 s,Material mat,Transform parent)
        {var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=p;go.transform.localScale=s;var col=go.GetComponent<Collider>();if(col){col.enabled=false;Object.Destroy(col);}go.GetComponent<Renderer>().sharedMaterial=mat;if(type==PrimitiveType.Cube)go.GetComponent<MeshFilter>().sharedMesh=GearDetail.Bevel;return go.transform;}
        public static Transform MakeGun(Transform parent,int type)
        {
            var w=IslandWorld.I;var root=new GameObject("Weapon / "+Weapon.All[type].name).transform;root.SetParent(parent,false);
            var weapon=Weapon.All[type];
            if(WeaponMeshBatch.TryCreate(root,type)){ConfigureOptic(root,weapon,Optic.None);return root;}
            if(weapon.category==WeaponClass.Pistol)
            {
                MeshPart(weapon.name+" slide",PrimitiveType.Cube,new Vector3(0,.035f,.08f),new Vector3(.11f,.12f,.28f),w.metal,root);
                var grip=MeshPart(weapon.name+" grip / magazine",PrimitiveType.Cube,new Vector3(0,-.1f,-.005f),new Vector3(.09f,.2f,.105f),w.dark,root);grip.localRotation=Quaternion.Euler(-14,0,0);
                var tube=MeshPart(weapon.name+" barrel",PrimitiveType.Cylinder,new Vector3(0,.03f,.23f),new Vector3(.045f,.05f,.045f),w.dark,root);tube.localRotation=Quaternion.Euler(90,0,0);
                MeshPart("Front sight",PrimitiveType.Cube,new Vector3(0,.11f,.19f),new Vector3(.02f,.035f,.025f),w.dark,root);
                MeshPart("Trigger guard",PrimitiveType.Cube,new Vector3(0,-.07f,.095f),new Vector3(.045f,.025f,.1f),w.dark,root);
                if(weapon.loot==LootKind.R1895||weapon.loot==LootKind.R45)
                {var cylinder=MeshPart("Revolver cylinder",PrimitiveType.Cylinder,new Vector3(0,.015f,.04f),new Vector3(.15f,.065f,.15f),w.dark,root);cylinder.localRotation=Quaternion.Euler(90,0,0);}
                if(weapon.pellets>1)
                {for(int side=-1;side<=1;side+=2){var twinBarrel=MeshPart("Sawed-off twin barrel",PrimitiveType.Cylinder,new Vector3(side*.04f,.035f,.2f),new Vector3(.065f,.15f,.065f),w.dark,root);twinBarrel.localRotation=Quaternion.Euler(90,0,0);}}
                if(weapon.loot==LootKind.Skorpion){MeshPart("Folded machine-pistol stock",PrimitiveType.Cube,new Vector3(.08f,.025f,-.1f),new Vector3(.025f,.045f,.3f),w.dark,root);grip.localScale=new Vector3(.09f,.26f,.105f);}
                ConfigureOptic(root,weapon,Optic.None);WeaponMeshBatch.Compact(root,type);return root;
            }
            float length=weapon.category==WeaponClass.Sniper?1.3f:weapon.Scoped?1.2f:weapon.category==WeaponClass.SMG?.62f:weapon.category==WeaponClass.LMG?1.12f:.9f;
            Material furniture=type==0||type==8||type==11||type==12||weapon.loot==LootKind.LeeEnfield?w.wood:type==5?w.wood:w.metal;
            MeshPart("Receiver",PrimitiveType.Cube,new Vector3(0,0,.1f),new Vector3(.16f,.2f,.5f),w.dark,root);
            MeshPart("Handguard",PrimitiveType.Cube,new Vector3(0,.01f,length*.48f),new Vector3(.14f,.15f,length*.5f),furniture,root);
            var barrel=MeshPart("Barrel",PrimitiveType.Cylinder,new Vector3(0,.025f,length*.85f),new Vector3(.055f,length*.2f,.055f),w.dark,root);barrel.localRotation=Quaternion.Euler(90,0,0);
            var muzzle=MeshPart("Muzzle brake",PrimitiveType.Cylinder,new Vector3(0,.025f,length*1.04f),new Vector3(.09f,.07f,.09f),w.metal,root);muzzle.localRotation=Quaternion.Euler(90,0,0);
            MeshPart("Stock",PrimitiveType.Cube,new Vector3(0,-.02f,-.29f),new Vector3(.13f,.19f,.3f),furniture,root);
            var mag=MeshPart("Magazine",PrimitiveType.Cube,new Vector3(0,-.21f,.1f),new Vector3(.1f,.28f,.14f),w.dark,root);mag.localRotation=Quaternion.Euler(-12,0,0);
            MeshPart("Pistol grip",PrimitiveType.Cube,new Vector3(0,-.17f,-.11f),new Vector3(.1f,.22f,.12f),w.dark,root);
            for(int i=0;i<6;i++){MeshPart("Rail",PrimitiveType.Cube,new Vector3(0,.13f,.1f+i*.065f),new Vector3(.17f,.025f,.032f),w.metal,root);MeshPart("Vent",PrimitiveType.Cube,new Vector3(.074f,.01f,.25f+i*.06f),new Vector3(.005f,.05f,.025f),w.dark,root);}
            MeshPart("Energy chamber",PrimitiveType.Cube,new Vector3(.084f,.04f,.09f),new Vector3(.008f,.045f,.22f),weapon.Scoped?w.gold:w.cyan,root);
            MeshPart("Optic base",PrimitiveType.Cube,new Vector3(0,.16f,.02f),new Vector3(.12f,.05f,.22f),w.dark,root);
            MeshPart("Optic bridge",PrimitiveType.Cube,new Vector3(0,.26f,.02f),new Vector3(.17f,.035f,.08f),w.metal,root);
            for(int i=-1;i<=1;i+=2)MeshPart("Optic support",PrimitiveType.Cube,new Vector3(i*.07f,.215f,.02f),new Vector3(.03f,.11f,.08f),w.metal,root);
            if(weapon.Scoped){var scope=MeshPart("Long range optic",PrimitiveType.Cylinder,new Vector3(0,.24f,.05f),new Vector3(.18f,.23f,.18f),w.dark,root);scope.localRotation=Quaternion.Euler(90,0,0);}
            GearDetail.Weapon(root,type);
            if(weapon.loot==LootKind.AUG||weapon.loot==LootKind.QBZ||weapon.loot==LootKind.Groza||weapon.loot==LootKind.QBU||weapon.loot==LootKind.DBS)
            {mag.localPosition=new Vector3(0,-.2f,-.28f);MeshPart("Bullpup rear receiver",PrimitiveType.Cube,new Vector3(0,.005f,-.25f),new Vector3(.17f,.22f,.4f),w.dark,root);}
            if(weapon.loot==LootKind.Bizon)
            {mag.gameObject.SetActive(false);var tube=MeshPart("Helical magazine",PrimitiveType.Cylinder,new Vector3(0,-.13f,.27f),new Vector3(.13f,.24f,.13f),w.dark,root);tube.localRotation=Quaternion.Euler(90,0,0);}
            if(weapon.loot==LootKind.VSS){var silencer=MeshPart("Integral suppressor",PrimitiveType.Cylinder,new Vector3(0,.025f,length*.83f),new Vector3(.12f,.3f,.12f),w.dark,root);silencer.localRotation=Quaternion.Euler(90,0,0);}
            if(weapon.loot==LootKind.S1897){mag.gameObject.SetActive(false);MeshPart("Pump fore-end",PrimitiveType.Cube,new Vector3(0,-.06f,.55f),new Vector3(.16f,.14f,.3f),w.wood,root);}
            if(weapon.loot==LootKind.M16A4||weapon.loot==LootKind.Thompson)MeshPart("Carry sight bridge",PrimitiveType.Cube,new Vector3(0,.25f,.08f),new Vector3(.12f,.055f,.3f),w.dark,root);
            if(weapon.category==WeaponClass.LMG)
            {
                mag.gameObject.SetActive(false);
                if(type==11)MeshPart("DP-28 pan magazine",PrimitiveType.Cylinder,new Vector3(0,.17f,.18f),new Vector3(.42f,.035f,.42f),w.dark,root);
                else {MeshPart(weapon.name+" belt box",PrimitiveType.Cube,new Vector3(0,-.2f,.16f),new Vector3(.3f,.23f,.27f),w.wood,root);for(int i=0;i<7;i++)MeshPart("Exposed belt cartridge",PrimitiveType.Cube,new Vector3(-.17f+i*.035f,.07f,.16f),new Vector3(.022f,.02f,.09f),w.gold,root);}
                for(int side=-1;side<=1;side+=2){var leg=MeshPart("Folded bipod",PrimitiveType.Cylinder,new Vector3(side*.1f,-.08f,.69f),new Vector3(.025f,.19f,.025f),w.dark,root);leg.localRotation=Quaternion.Euler(78,side*9,0);}
            }
            if(weapon.category==WeaponClass.Sniper)
            {MeshPart("Bolt handle",PrimitiveType.Sphere,new Vector3(.13f,.035f,-.02f),Vector3.one*.06f,w.metal,root);mag.localScale=new Vector3(.1f,.1f,.16f);mag.localPosition=new Vector3(0,-.14f,.1f);}
            if(weapon.loot==LootKind.LeeEnfield)
            {
                MeshPart("Lee-Enfield wooden fore-end",PrimitiveType.Cube,new Vector3(0,-.06f,.75f),new Vector3(.145f,.12f,.62f),w.wood,root);
                MeshPart("Lee-Enfield steel barrel band",PrimitiveType.Cube,new Vector3(0,.005f,.91f),new Vector3(.16f,.2f,.045f),w.dark,root);
                mag.localScale=new Vector3(.11f,.18f,.18f);mag.localPosition=new Vector3(0,-.19f,.1f);
            }
            if(type==12)
            {
                mag.gameObject.SetActive(false);barrel.gameObject.SetActive(false);muzzle.gameObject.SetActive(false);
                for(int i=0;i<2;i++){var tube=MeshPart("S686 over-under barrel",PrimitiveType.Cylinder,new Vector3(0,.025f+i*.055f,.75f),new Vector3(.05f,.34f,.05f),w.dark,root);tube.localRotation=Quaternion.Euler(90,0,0);}
            }
            ConfigureOptic(root,weapon,Optic.None);WeaponMeshBatch.Compact(root,type);return root;
        }
        protected void Animate(float speed,float elapsed=-1)
        {
            float dt=elapsed>=0?elapsed:Time.deltaTime;poseTime+=dt;float distance=0;var game=StormGame.I;
            if(!isPlayer&&game&&game.cam)distance=(transform.position-game.cam.transform.position).sqrMagnitude;
            detailClock-=dt;if(detailClock<=0){detailClock=.25f;bool detailed=isPlayer||distance<90*90;
                if(detailed!=detailedMotion){detailedMotion=detailed;if(secondaryMotion!=null)foreach(var spring in secondaryMotion)if(spring)spring.enabled=detailed;}}
            float interval=isPlayer||distance<100*100?0:distance<300*300?.08f:.25f;
            if(poseTime<interval)return;long motionStart=FrameCosts.Begin();try{CharacterRig?.Ground(speed,poseTime);}finally{FrameCosts.End(motionStart,ref FrameCosts.Motion);}poseTime=0;
        }
        public void SetFemaleAirbornePose(DeploymentStage stage)
        {CharacterRig?.Airborne(stage);}
    }

}
