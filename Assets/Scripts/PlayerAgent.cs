using UnityEngine;
using Input = Stormfall.NetworkInput;
using UnityEngine.Rendering;
using System.Collections;

namespace Stormfall
{
    public partial class PlayerAgent : Combatant
    {
        readonly System.Collections.Generic.List<LootPickup> nearbySupplies=new System.Collections.Generic.List<LootPickup>();
        public int weaponIndex,upgrade,medkits=0,bandages=0,cells=0,grenades=0;
        // Player-only bonuses belong to easy mode; cached/networked upgrades must not bypass this.
        public int EffectiveUpgrade=>StormGame.I&&StormGame.I.difficulty==0?Mathf.Clamp(upgrade,0,3):0;
        public int[] magazines=new int[Weapon.All.Length],reserves=new int[6];
        public int ReserveAmmo=>reserves[(int)Current.ammunition];
        public bool[] owned=new bool[Weapon.All.Length];
        public int[] optics=new int[8];
        public Optic[] mountedOptics=new Optic[Weapon.All.Length];
        public Optic CurrentOptic=>HasWeapon?mountedOptics[weaponIndex]:Optic.None;
        public float ScopeZoom=>!HasWeapon?1:EquipmentRules.BuiltInZoom(Current)>0?EquipmentRules.BuiltInZoom(Current):EquipmentRules.Zoom(CurrentOptic);
        public string ScopeName=>!HasWeapon?"无武器":EquipmentRules.BuiltInZoom(Current)>0?"内置 "+ScopeZoom.ToString("0.#")+"倍镜":EquipmentRules.OpticNames[(int)CurrentOptic];
        public bool MountOptic(Optic optic)
        {
            if(NetworkSession.QueueAction(this,"optic",(int)optic))return false;
            if((int)optic<0||(int)optic>7||!CanUseEquipment||!HasWeapon||!EquipmentRules.Compatible(Current,optic)||optic==CurrentOptic||optic!=Optic.None&&optics[(int)optic]<=0)return false;
            // Switching sights is reversible: the previous sight stays in the bag.
            if(CurrentOptic!=Optic.None)optics[(int)CurrentOptic]++;
            if(optic!=Optic.None)optics[(int)optic]--;
            mountedOptics[weaponIndex]=optic;SaveWeaponSlot();burstRemaining=0;RefreshOpticVisual();return true;
        }
        void RefreshOpticVisual()
        {
            if(weaponModel){ConfigureOptic(weaponModel,Current,CurrentOptic);DisableViewShadows(weaponModel);}
            if(gun){ConfigureOptic(gun,Current,CurrentOptic);worldWeaponRenderers=gun.GetComponentsInChildren<Renderer>(true);}
            SetPerspective(thirdPerson);StormGame.I.cam.GetComponent<VisualPipeline>()?.ResetTemporal("optic changed");
        }
        public void AutoMountOptic()
        {
            if(!HasWeapon||CurrentOptic!=Optic.None||EquipmentRules.BuiltInZoom(Current)>0)return;
            for(int i=7;i>0;i--)if(optics[i]>0&&MountOptic((Optic)i))return;
        }
        public bool CycleOptic()
        {
            if(!CanUseEquipment||!HasWeapon)return false;
            int start=(int)CurrentOptic;
            for(int step=1;step<8;step++)if(MountOptic((Optic)((start+step)%8))){StormGame.I.Toast("已切换 "+ScopeName);return true;}
            StormGame.I.Toast(EquipmentRules.BuiltInZoom(Current)>0?"该枪使用内置瞄准镜":"没有可切换的兼容瞄准镜");return false;
        }
        public void AcquireOptic(Optic optic,int quantity=1)
        {
            if((int)optic<=0||(int)optic>7||quantity<=0)return;
            optics[(int)optic]+=quantity;
            if(HasWeapon&&CurrentOptic==Optic.None)MountOptic(optic);
        }
        public override void DropEquipment()
        {
            base.DropEquipment();
            // Shared by survival and arena deaths. Arena may already have emitted
            // these supplies; cleared counts make this path safe in both modes.
            for(int i=0;i<reserves.Length;i++)if(reserves[i]>0){var ammo=StormGame.I.SpawnLoot(transform.position+Vector3.up*.12f,Weapon.AmmoLoot((AmmoType)i));ammo.ammoCount=reserves[i];reserves[i]=0;}
            for(int i=0;i<medkits;i++)StormGame.I.SpawnLoot(transform.position+Vector3.up*.12f,LootKind.Medkit);
            for(int i=0;i<bandages;i++)StormGame.I.SpawnLoot(transform.position+Vector3.up*.12f,LootKind.Bandage);
            for(int i=0;i<cells;i++)StormGame.I.SpawnLoot(transform.position+Vector3.up*.12f,LootKind.Shield);
            if(grenades>0)StormGame.I.SpawnLoot(transform.position+Vector3.up*.12f,LootKind.Grenade).quantity=grenades;
            medkits=bandages=cells=grenades=0;
            SaveWeaponSlot();bool carried=false;
            for(int i=0;i<3;i++)if(!weaponSlots[i].Empty){carried=true;DropSlotContents(i,transform.position+Vector3.up*.15f+transform.right*(i-1)*.3f);}
            if(!carried)foreach(var scope in mountedOptics)if(scope!=Optic.None)optics[(int)scope]++;
            SelectedWeaponSlot=-1;System.Array.Clear(owned,0,owned.Length);
            System.Array.Clear(mountedOptics,0,mountedOptics.Length);
            for(int i=1;i<optics.Length;i++)if(optics[i]>0){var item=StormGame.I.SpawnLoot(transform.position+Vector3.up*.2f+transform.forward*.7f,EquipmentRules.ScopeLoot((Optic)i));item.quantity=optics[i];optics[i]=0;}
        }
        public float yaw=45,pitch=8,hurt,hitMarker,headMarker,reloadRemaining,useRemaining,dashCooldown,stamina=100;
        public bool aiming,sprinting,crouching,thirdPerson,handsSelected;
        public bool aimPreview;
        public const float WalkSpeed=5.5f*1.05f,SpawnWalkSpeed=5.2f*1.05f;
        public string useLabel="";
        public LootPickup nearby;
        public RoverVehicle vehicle,nearbyVehicle;
        public float damageDealt;
        float gravity,fireTime,recoil,slideTimer,stepTimer,useDuration;
        public float RecoilAmount=>recoil;
        int burstRemaining,burstWeapon;
        bool usingShield,usingBandage;
        public bool UsingBandage=>usingBandage;
        public ItemUsePresentation ItemPresentation {get;private set;}
        public bool UsingShield=>usingShield;
        public const float GrenadeReleaseTime=.42f,GrenadeActionDuration=.78f;
        float throwElapsed=-1;int throwVersion;bool throwPending;
        public bool GrenadeAnimating=>throwElapsed>=0;
        public float GrenadeProgress=>Mathf.Clamp01(throwElapsed/GrenadeActionDuration);
        public bool GrenadeReleased=>GrenadeAnimating&&!throwPending;
        bool CanUseEquipment=>StormGame.I&&StormGame.I.InMatch&&!StormGame.I.paused&&!dead&&deployment==DeploymentStage.Landed&&!water.swimming&&!vehicle&&!Vaulting;
        Vector3 slideDirection;
        float vaultTimer,vaultCooldown,vaultHeight,cameraDistance=-1;Vector3 vaultFrom,vaultTo;
        const float VaultDuration=.55f,VaultBodyHeight=1.15f;
        static readonly RaycastHit[] cameraOcclusionHits=new RaycastHit[64];
        public bool Vaulting=>vaultTimer>0;
        Transform viewmodel,weaponModel,arms,fists,leftFist,rightFist;
        Renderer[] bodyRenderers,worldWeaponRenderers;
        public bool HasWeapon=>owned[weaponIndex]&&!handsSelected;
        public bool IsScoped=>!dead&&StormGame.I.InMatch&&aiming&&HasWeapon&&(CurrentOptic!=Optic.None||EquipmentRules.BuiltInZoom(Current)>0)&&deployment==DeploymentStage.Landed&&!vehicle&&!water.swimming&&!Vaulting&&!GrenadeAnimating&&reloadRemaining<=0&&useRemaining<=0&&!StormGame.I.GameplayMouseBlocked;
        public bool ReflexADS=>IsScoped&&ScopeZoom==1;
        public float LookSensitivity=>aiming?Mathf.Tan(StormGame.I.cam.fieldOfView*Mathf.Deg2Rad*.5f)/Mathf.Tan(EquipmentRules.HipFieldOfView*Mathf.Deg2Rad*.5f):1;
        public void ApplyLook(Vector2 delta){yaw+=delta.x*StormGame.I.sensitivity*LookSensitivity;pitch=Mathf.Clamp(pitch-delta.y*StormGame.I.sensitivity*LookSensitivity,-82,82);}
        bool ShowViewWeapon=>HasWeapon&&deployment==DeploymentStage.Landed&&!water.swimming&&!vehicle&&(ReflexADS||!thirdPerson&&!aiming);
        public Weapon Current {get{return Weapon.All[weaponIndex];}}
        public float ReloadFraction {get{return reloadRemaining>0?1-reloadRemaining/Current.reload:0;}}
        public float UseFraction {get{return useRemaining>0?1-useRemaining/useDuration:0;}}

        public override void Setup(bool p,string n)
        {
            base.Setup(true,n);thirdPerson=PlayerPrefs.GetInt("storm.thirdperson",1)==1;armor=0;gun.gameObject.SetActive(false);bodyRenderers=visual.GetComponentsInChildren<Renderer>();
            // The local body must keep skinning even when only its shadow is in view.
            foreach(var r in bodyRenderers)if(r is SkinnedMeshRenderer skin)skin.updateWhenOffscreen=true;
            worldWeaponRenderers=gun.GetComponentsInChildren<Renderer>(true);
            viewmodel=new GameObject("First person weapon rig").transform;viewmodel.SetParent(StormGame.I.cam.transform,false);viewmodel.localPosition=new Vector3(.25f,-.26f,.5f);viewmodel.localScale=Vector3.one*.64f;
            arms=new GameObject("Operator gloves").transform;arms.SetParent(viewmodel,false);
            var w=IslandWorld.I;
            var left=MeshPart("Supporting forearm",PrimitiveType.Capsule,new Vector3(-.18f,-.16f,.25f),new Vector3(.15f,.28f,.15f),w.dark,arms);left.localRotation=Quaternion.Euler(65,20,15);
            var right=MeshPart("Trigger forearm",PrimitiveType.Capsule,new Vector3(.13f,-.24f,-.14f),new Vector3(.16f,.3f,.16f),w.dark,arms);right.localRotation=Quaternion.Euler(35,-10,-10);
            MeshPart("Glove",PrimitiveType.Sphere,new Vector3(.02f,-.13f,-.11f),new Vector3(.17f,.17f,.2f),w.metal,arms);
            ChangeModel();BuildFists();DisableViewShadows(viewmodel);DisableViewShadows(fists);
            ItemPresentation=gameObject.AddComponent<ItemUsePresentation>();ItemPresentation.Initialize(this);
        }
        static void DisableViewShadows(Transform root)
        {foreach(var r in root.GetComponentsInChildren<Renderer>(true)){r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;}}
        void ChangeModel(){if(weaponModel){weaponModel.gameObject.SetActive(false);Destroy(weaponModel.gameObject);}weaponModel=MakeGun(viewmodel,weaponIndex);DisableViewShadows(weaponModel);}
        public void SwitchWeapon(int index)
        {
            if(index<0||index>=Weapon.All.Length||!owned[index])return;
            for(int i=0;i<3;i++)if(weaponSlots[i].index==index){SelectWeaponSlot(i);return;}
            // Directly provisioned validation actors can still exercise each gun without a pickup.
            SaveWeaponSlot();SelectedWeaponSlot=-1;weaponIndex=index;PresentSelectedWeapon();
        }
        void PresentSelectedWeapon()
        {CancelGrenade();burstRemaining=0;handsSelected=false;reloadRemaining=0;useRemaining=0;ChangeModel();gun.gameObject.SetActive(false);EquipVisual(weaponIndex);worldWeaponRenderers=gun.GetComponentsInChildren<Renderer>(true);RefreshOpticVisual();StormFX.I.Reload();}
        public bool OwnsClass(WeaponClass category){for(int i=0;i<owned.Length;i++)if(owned[i]&&Weapon.All[i].category==category)return true;return false;}
        public void CycleClass(WeaponClass category)
        {for(int j=1;j<=owned.Length;j++){int n=(weaponIndex+j)%owned.Length;if(owned[n]&&Weapon.All[n].category==category){SwitchWeapon(n);return;}}}
        public void CycleWeapon(int direction)
        {
            if(SelectedWeaponSlot>=0){for(int j=1;j<=3;j++){int n=(SelectedWeaponSlot+(direction<0?-j:j)+3)%3;if(!weaponSlots[n].Empty){SelectWeaponSlot(n);return;}}return;}
            for(int j=1;j<=owned.Length;j++){int n=(weaponIndex+(direction<0?-j:j)+owned.Length)%owned.Length;if(owned[n]){SwitchWeapon(n);return;}}
        }
        void Update()
        {
            if(NetworkSession.Waiting||!NetworkSession.ShouldSimulate(this))return;
            using(NetworkSession.Scope(this))TickNetworkPlayer();
        }
        void TickNetworkPlayer()
        {
            var g=StormGame.I;if(!CanUseEquipment)burstRemaining=0;if(dead||!g.InMatch||g.paused){ReadSprintInput(false,false,true,Time.unscaledTime);return;}float dt=Time.deltaTime;
            if(!g.automated)ReadSprintInput(Input.GetKeyDown(KeyCode.W),Input.GetKey(KeyCode.W),g.GameplayMouseBlocked,Time.unscaledTime);
            if(!g.automated&&!g.GameplayMouseBlocked&&Input.GetKeyDown(KeyCode.N))g.ToggleNightVision();
            hurt=Mathf.MoveTowards(hurt,0,dt*.8f);hitMarker=Mathf.MoveTowards(hitMarker,0,dt*3);headMarker=Mathf.MoveTowards(headMarker,0,dt*2);dashCooldown=Mathf.Max(0,dashCooldown-dt);vaultCooldown=Mathf.Max(0,vaultCooldown-dt);recoil=Mathf.Lerp(recoil,0,dt*13);
            if(!g.automated&&!g.GameplayMouseBlocked){ApplyLook(new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y")));}
            if(!g.automated&&Input.GetKeyDown(KeyCode.V))SetPerspective(!thirdPerson);
            if(vaultTimer>0){TickWindowVault(dt);return;}
            if(deployment!=DeploymentStage.Landed){nearby=null;nearbyVehicle=null;aiming=sprinting=false;if(deployment==DeploymentStage.SpawnIsland){UpdateSpawnIsland(dt);return;}transform.rotation=deployment==DeploymentStage.Aboard&&g.flight?g.flight.aircraft.rotation:Quaternion.Euler(0,yaw,0);if(!g.automated&&Input.GetKeyDown(KeyCode.F)&&g.flight)g.flight.Jump(this);return;}
            nearbyVehicle=null;if(!vehicle)foreach(var v in RoverVehicle.All)if(v.Available&&(v.transform.position-transform.position).sqrMagnitude<25){nearbyVehicle=v;break;}
            if(!g.automated&&Input.GetKeyDown(KeyCode.J)&&g.state==MatchState.Playing){if(vehicle)vehicle.Exit();else if(nearbyVehicle)nearbyVehicle.Enter(this);}
            if(vehicle){burstRemaining=0;aiming=sprinting=false;nearby=null;return;}
            ApplyBodyHeading();
            Vector2 input=g.automated||g.GameplayMouseBlocked?Vector2.zero:new Vector2(Input.GetAxisRaw("Horizontal"),Input.GetAxisRaw("Vertical"));input=Vector2.ClampMagnitude(input,1);
            if(water.Step(input,SprintRequested&&stamina>0,!g.automated&&!g.GameplayMouseBlocked&&(Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)),!g.automated&&Input.GetKey(KeyCode.Space),yaw,pitch,dt))
            {ResetStance();burstRemaining=0;aiming=false;nearby=null;nearbyVehicle=null;slideTimer=0;gravity=0;TickSprint(input,SprintRequested,dt,true);return;}
            if(!g.automated&&!g.GameplayMouseBlocked&&useRemaining>0&&Input.GetMouseButtonDown(1))CancelTreatment();
            bool dropping=false;
            aiming=HasWeapon&&!dropping&&!GrenadeAnimating&&!g.GameplayMouseBlocked&&(aimPreview||!g.automated&&Input.GetMouseButton(1))&&reloadRemaining<=0&&useRemaining<=0;
            if(!g.automated&&!g.GameplayMouseBlocked)
            {
                if(Input.GetKeyDown(KeyCode.LeftControl)||Input.GetKeyDown(KeyCode.RightControl))TrySetStance(crouching?PlayerStance.Standing:PlayerStance.Crouching);
                if(Input.GetKeyDown(KeyCode.Z))TrySetStance(prone?PlayerStance.Standing:PlayerStance.Prone);
            }
            TickStance(dt);TickSprint(input,SprintRequested,dt);
            float speed=prone?1.25f:crouching?2.6f:sprinting?8.6f:aiming?3.5f:WalkSpeed;
            Vector3 move=(transform.forward*input.y+transform.right*input.x)*speed;
            if(slideTimer>0){slideTimer-=dt;move=slideDirection*(10+slideTimer*4);}
            if(dropping){gravity=-9;if(transform.position.y<IslandWorld.Height(transform.position.x,transform.position.z)+2){g.state=MatchState.Playing;StormFX.I.Burst(transform.position,new Color(.6f,.57f,.43f,.6f),35,4,1.2f,1.4f,true);g.Announce("已抵达战区", "搜刮装备 · 留意下一安全区");}}
            else {gravity=motor.isGrounded?-2:gravity-24*dt;if(!g.automated&&!g.GameplayMouseBlocked&&Input.GetKeyDown(KeyCode.Space)&&motor.isGrounded&&!crouching&&!prone){if(TryWindowVault()){burstRemaining=0;useRemaining=0;return;}gravity=8;useRemaining=0;}}
            if(!g.automated&&Input.GetKeyDown(KeyCode.F)&&!g.GameplayMouseBlocked&&!prone&&!crouching&&dashCooldown<=0&&!dropping&&stamina>20)
            {dashCooldown=16;stamina-=20;Vector3 dir=move.sqrMagnitude>1?move.normalized:transform.forward;slideDirection=dir;slideTimer=.25f;StormFX.I.RingAt(transform.position+Vector3.up*.2f,4,Color.cyan);StormFX.I.Burst(Eye,Color.cyan,30,5,.3f,.6f);}
            Vector3 old=transform.position;MoveGrounded(move,gravity,dt);velocity=(transform.position-old)/Mathf.Max(dt,.001f);Animate(new Vector2(velocity.x,velocity.z).magnitude);
            stepTimer-=dt;if(motor.isGrounded&&input.sqrMagnitude>.1f&&stepTimer<=0){stepTimer=sprinting?.29f:.43f;StormFX.I.Step(transform.position);}
            TickActions(dt);
            if(!g.automated&&!dropping&&!g.GameplayMouseBlocked)
            {
                for(int i=0;i<3;i++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i)))SelectWeaponSlot(i);
                if(!g.GameplayMouseBlocked&&Input.mouseScrollDelta.y!=0)CycleWeapon(Input.mouseScrollDelta.y>0?1:-1);
                if(Input.GetKeyDown(KeyCode.R))BeginReload();
                if(Input.GetKeyDown(KeyCode.H))RequestTreatment(0);
                if(Input.GetKeyDown(KeyCode.T))RequestTreatment(1);
                if(Input.GetKeyDown(KeyCode.Q))RequestTreatment(2);
                if(Input.GetKeyDown(KeyCode.G))ThrowGrenade();
                if(Input.GetKeyDown(KeyCode.X)){CancelGrenade();burstRemaining=0;handsSelected=!handsSelected;reloadRemaining=useRemaining=0;}
                if(!g.GameplayMouseBlocked&&(!HasWeapon||Current.Automatic?Input.GetMouseButton(0):Input.GetMouseButtonDown(0))&&!sprinting){if(HasWeapon)TryFire();else TryPunch();}
            }
            if(transform.position.y<-35&&!water.swimming)Damage(1000,null,false,true);
        }
        void UpdateSpawnIsland(float dt)
        {
            var g=StormGame.I;
            StepSpawnIsland(g.automated?Vector2.zero:new Vector2(Input.GetAxisRaw("Horizontal"),Input.GetAxisRaw("Vertical")),SprintRequested,!g.automated&&Input.GetKeyDown(KeyCode.Space),dt);
        }
        public void StepSpawnIsland(Vector2 input,bool run,bool jump,float dt)
        {
            if(deployment!=DeploymentStage.SpawnIsland)return;
            var g=StormGame.I;transform.rotation=Quaternion.Euler(0,yaw,0);input=Vector2.ClampMagnitude(input,1);
            TickSprint(input,run,dt);bool sprint=sprinting;float speed=sprint?7.6f:SpawnWalkSpeed;gravity=motor.isGrounded?-2:gravity-24*dt;
            if(jump&&motor.isGrounded)gravity=8;
            Vector3 old=transform.position;MoveGrounded((transform.forward*input.y+transform.right*input.x)*speed,gravity,dt);
            if(g.flight){Vector3 delta=transform.position-g.flight.spawnIslandCenter;delta.y=0;float max=Mathf.Max(8,AirborneDeployment.SpawnIslandRadius-3);if(delta.magnitude>max){delta=delta.normalized*max;Teleport(new Vector3(g.flight.spawnIslandCenter.x+delta.x,transform.position.y,g.flight.spawnIslandCenter.z+delta.z));}}
            velocity=(transform.position-old)/Mathf.Max(.001f,dt);Animate(new Vector2(velocity.x,velocity.z).magnitude);stepTimer-=dt;if(motor.isGrounded&&input.sqrMagnitude>.1f&&stepTimer<=0){stepTimer=sprint?.29f:.43f;StormFX.I.Step(transform.position);}
        }
        public bool TryWindowVault()
        {
            if(deployment!=DeploymentStage.Landed||prone||vaultCooldown>0||!motor.isGrounded)return false;Vector3 f=transform.forward,low=transform.position+Vector3.up*.6f;
            if(!Physics.Raycast(low,f,out var hit,1.35f,~0,QueryTriggerInteraction.Ignore))return false;
            var building=hit.collider.GetComponentInParent<BuildingTraversal>();if(!building||building.windows==null)return false;
            foreach(var window in building.windows)
            {
                Vector3 sill=building.transform.TransformPoint(window.sill),normal=building.transform.TransformDirection(window.outward);
                Vector3 toward=sill-transform.position;toward.y=0;
                if(toward.magnitude>1.65f||sill.y-transform.position.y<.35f||sill.y-transform.position.y>1.2f)continue;
                Vector3 direction=Vector3.Dot(toward,normal)>0?normal:-normal;
                if(Vector3.Dot(f,direction)<.7f||Vector3.Cross(toward,direction).magnitude>.45f)continue;
                // Start below the lintel so an upstairs floor cannot be mistaken for the landing.
                Vector3 probe=sill+direction*.95f+Vector3.up*.1f;
                if(!Physics.Raycast(probe,Vector3.down,out var floor,5f,~0,QueryTriggerInteraction.Ignore)||floor.normal.y<.7f)continue;
                float drop=floor.point.y-transform.position.y;if(drop>.55f||drop< -3.8f)continue;
                vaultFrom=transform.position;vaultTo=floor.point+Vector3.up*.06f;vaultHeight=sill.y+.06f;
                bool clear=true;
                for(int i=0;i<=24;i++)if(!VaultSpaceClear(VaultPosition(i/24f),VaultBodyHeight)){clear=false;break;}
                if(!clear||!VaultSpaceClear(vaultTo,1.8f))continue;
                motor.height=VaultBodyHeight;motor.center=Vector3.up*(VaultBodyHeight*.5f);motor.enabled=false;
                vaultTimer=VaultDuration;vaultCooldown=VaultDuration+.25f;aiming=sprinting=false;crouching=true;return true;
            }
            return false;
        }
        bool VaultSpaceClear(Vector3 feet,float height)
        {
            float radius=motor.radius;
            foreach(var col in Physics.OverlapCapsule(feet+Vector3.up*(radius+.025f),feet+Vector3.up*(height-radius),radius,~0,QueryTriggerInteraction.Ignore))
                if(col.transform!=transform&&!col.transform.IsChildOf(transform))return false;
            return true;
        }
        Vector3 VaultPosition(float t)
        {
            Vector3 raisedFrom=new Vector3(vaultFrom.x,vaultHeight,vaultFrom.z),raisedTo=new Vector3(vaultTo.x,vaultHeight,vaultTo.z);
            if(t<.25f)return Vector3.Lerp(vaultFrom,raisedFrom,Mathf.SmoothStep(0,1,t/.25f));
            if(t<.75f)return Vector3.Lerp(raisedFrom,raisedTo,Mathf.SmoothStep(0,1,(t-.25f)/.5f));
            return Vector3.Lerp(raisedTo,vaultTo,Mathf.SmoothStep(0,1,(t-.75f)/.25f));
        }
        void TickWindowVault(float dt)
        {
            vaultTimer-=dt;float t=1-Mathf.Clamp01(vaultTimer/VaultDuration);Vector3 next=VaultPosition(t);
            if(!VaultSpaceClear(next,VaultBodyHeight))vaultTimer=0;else transform.position=next;
            transform.rotation=Quaternion.Euler(0,yaw,0);Animate(5.5f);
            if(vaultTimer<=0){motor.height=VaultSpaceClear(transform.position,1.8f)?1.8f:VaultBodyHeight;crouching=motor.height<1.8f;motor.center=Vector3.up*(motor.height*.5f);motor.enabled=true;gravity=-2;}
        }
        public void SetPerspective(bool value)
        {
            thirdPerson=value;
            if(viewmodel) viewmodel.gameObject.SetActive(ShowViewWeapon);
            if(fists) fists.gameObject.SetActive(!value&&!HasWeapon&&deployment==DeploymentStage.Landed&&!water.swimming);
            PresentWorldBody(vehicle||value&&!IsScoped);
        }
        void PresentWorldBody(bool visible)
        {
            // Hide the surface from the eye camera without removing the full animated shadow.
            var mode=visible?ShadowCastingMode.On:ShadowCastingMode.ShadowsOnly;
            if(bodyRenderers!=null)foreach(var r in bodyRenderers)if(r){r.enabled=true;r.shadowCastingMode=mode;}
            if(gun)gun.gameObject.SetActive(HasWeapon&&!water.swimming&&!vehicle);
            if(worldWeaponRenderers!=null)foreach(var r in worldWeaponRenderers)if(r){r.enabled=true;r.shadowCastingMode=mode;}
        }
        public bool TryPunch()=>melee.TryStart(StormGame.I.cam.transform.forward);
        public void TickActions(float dt)
        {
            if(!StormGame.I.InMatch||StormGame.I.paused)return;
            if(!CanUseEquipment){burstRemaining=0;reloadRemaining=useRemaining=0;return;}
            TickBurst();
            if(reloadRemaining>0){reloadRemaining-=dt;if(reloadRemaining<=0){int count=Mathf.Min(Current.capacity-magazines[weaponIndex],reserves[(int)Current.ammunition]);magazines[weaponIndex]+=count;reserves[(int)Current.ammunition]-=count;StormFX.I.Reload();}}
            if(useRemaining>0){if(sprinting){useRemaining=0;return;}useRemaining=Mathf.Max(0,useRemaining-dt);if(useRemaining==0){float restored;
                if(usingShield){if(cells<=0||armor>=100)return;restored=Mathf.Min(75,100-armor);cells--;armor+=restored;}
                else if(usingBandage){if(bandages<=0||health>=100)return;restored=Mathf.Min(25,100-health);bandages--;health+=restored;}
                else{if(medkits<=0||health>=100)return;restored=Mathf.Min(75,100-health);medkits--;health+=restored;}
                ItemPresentation.Complete(usingShield,restored);}}
        }
        public bool CancelTreatment(bool notify=true)
        {
            if(useRemaining<=0)return false;
            useRemaining=0;ItemPresentation?.Cancel();
            if(notify)StormGame.I.Toast("已取消治疗 · 道具未消耗");return true;
        }
        public bool RequestTreatment(int kind)
        {
            if(NetworkSession.QueueAction(this,"treat",kind))return false;
            if(!CanUseEquipment||sprinting)return false;
            if(kind==0&&medkits<=0)kind=1;
            int current=usingShield?2:usingBandage?1:0;
            if(useRemaining>0&&kind==current){CancelTreatment();return false;}
            if(kind==2?(cells<=0||armor>=100):(health>=100||(kind==1?bandages<=0:medkits<=0)))
            {StormGame.I.Toast(kind==2?(cells<=0?"没有护盾电池":"护盾已满"):(health>=100?"生命已满":"没有可用的治疗道具"));return false;}
            CancelTreatment(false);return kind==1?BeginBandage():BeginUse(kind==2);
        }
        public bool BeginReload()
        {if(!CanUseEquipment||!HasWeapon||reloadRemaining>0||magazines[weaponIndex]>=Current.capacity||reserves[(int)Current.ammunition]<=0)return false;CancelGrenade();burstRemaining=0;aiming=false;reloadRemaining=Current.reload;useRemaining=0;StormFX.I.Reload();return true;}
        public bool BeginUse(bool shield)
        {
            if(!shield&&medkits<=0)return BeginBandage();
            if(!CanUseEquipment||sprinting||useRemaining>0||shield&&(cells<=0||armor>=100)||!shield&&health>=100)return false;
            CancelGrenade();burstRemaining=0;aiming=false;reloadRemaining=0;usingShield=shield;usingBandage=false;
            useLabel=shield?"恢复护盾":"使用急救包";useDuration=shield?2.2f:3.2f;useRemaining=useDuration;return true;
        }
        public bool BeginBandage()
        {
            if(!CanUseEquipment||sprinting||useRemaining>0||bandages<=0||health>=100)return false;
            CancelGrenade();burstRemaining=0;aiming=false;reloadRemaining=0;usingShield=false;usingBandage=true;
            useLabel="使用绷带";useDuration=2;useRemaining=useDuration;return true;
        }
        public bool TryFire()
        {
            if(burstRemaining>0||!FireRound())return false;
            if(Current.burstCount>1){burstRemaining=Current.burstCount-1;burstWeapon=weaponIndex;}
            return true;
        }
        void TickBurst()
        {
            if(burstRemaining<=0)return;
            if(StormGame.I.GameplayMouseBlocked||weaponIndex!=burstWeapon||!HasWeapon||sprinting||useRemaining>0||reloadRemaining>0||GrenadeAnimating){burstRemaining=0;return;}
            if(Time.time<fireTime)return;
            if(magazines[weaponIndex]<=0){burstRemaining=0;fireTime=Time.time+Current.burstPause;return;}
            if(FireRound()&&--burstRemaining==0)fireTime=Time.time+Current.burstPause;
        }
        bool FireRound()
        {
            var g=StormGame.I;if(!CanUseEquipment||!HasWeapon||Time.time<fireTime||reloadRemaining>0)return false;if(magazines[weaponIndex]<=0){BeginReload();return false;}
            CancelGrenade();useRemaining=0;protectedUntil=0;magazines[weaponIndex]--;fireTime=Time.time+Current.interval;recoil=Current.category==WeaponClass.Sniper?.16f:Current.Scoped?.12f:.06f;
            Vector3 origin=g.cam.transform.position,dir=g.cam.transform.forward;
            Vector3 muzzle=CombatShot.SafeMuzzle(this,Eye+(thirdPerson?transform.forward:dir)*.6f+g.cam.transform.right*.12f-Vector3.up*.12f);
            StormFX.I.Muzzle(muzzle,dir,Current.color,true);StormFX.I.Gun(weaponIndex,muzzle,true);
            for(int i=0;i<Current.pellets;i++)
            {
                float spread=Current.spread*(aiming?.28f:1)*(1-EffectiveUpgrade*.1f);if(Current.pellets>1)spread=Current.spread;
                Vector2 rnd=Random.insideUnitCircle*Mathf.Tan(spread*Mathf.Deg2Rad);Vector3 ray=(dir+g.cam.transform.right*rnd.x+g.cam.transform.up*rnd.y).normalized;
                if(CombatShot.Resolve(this,origin,ray,muzzle,Current.range,out var hit,out var endpoint,out float shotDistance))
                {
                    endpoint=hit.point;var a=hit.collider.GetComponentInParent<Combatant>();
                    if(a)
                    {
                        bool head=hit.collider==a.headHitbox;
                        if(CombatShot.ApplyHit(this,a,Current,shotDistance,head,1+EffectiveUpgrade*.12f,out float dealt,out bool shield))
                        {damageDealt+=dealt;hitMarker=1;if(head)headMarker=1;StormFX.I.Hit(head);StormFX.I.Impact(hit.point,hit.normal,true,shield,head);}
                    }
                    else {var car=hit.collider.GetComponentInParent<RoverVehicle>();if(car)car.Damage(Current.DamageAtDistance(shotDistance),this);StormFX.I.Impact(hit.point,hit.normal,false,false);}
                }
                StormFX.I.BulletTrace(muzzle,endpoint,Current.category);
            }
            if(!g.automated)pitch=Mathf.Clamp(pitch-(Current.category==WeaponClass.Sniper?3.5f:Current.Scoped?2.5f:Current.pellets>1?3:Current.category==WeaponClass.LMG?1.4f:1)*(aiming?.7f:1),-82,82);
            StormFX.I.Burst(origin+g.cam.transform.right*.35f, new Color(1,.7f,.25f),1,2,.07f,.6f);
            return true;
        }
        public bool ThrowGrenade()
        {
            if(!CanUseEquipment||grenades<=0||GrenadeAnimating||!GrenadeReleasePoint(out _,out _))return false;
            burstRemaining=0;useRemaining=reloadRemaining=0;aiming=false;throwElapsed=0;throwPending=true;int version=++throwVersion;
            StartCoroutine(ThrowSequence(version));return true;
        }
        public void CancelGrenade(){throwVersion++;throwElapsed=-1;throwPending=false;}
        IEnumerator ThrowSequence(int version)
        {
            while(version==throwVersion&&throwElapsed<GrenadeActionDuration)
            {
                yield return null;if(version!=throwVersion)yield break;
                if(StormGame.I.paused)continue;if(!CanUseEquipment){CancelGrenade();yield break;}
                throwElapsed+=Time.deltaTime;
                if(throwPending&&throwElapsed>=GrenadeReleaseTime){if(grenades<=0||!ReleaseGrenade()){CancelGrenade();yield break;}throwPending=false;}
            }
            if(version==throwVersion)CancelGrenade();
        }
        bool GrenadeReleasePoint(out Vector3 spawn,out Vector3 direction)
        {
            var cam=NetworkSession.AimCamera(this).transform;Vector3 origin=transform.position+Vector3.up*(motor.height-.35f);
            Vector3 target=EquipmentAim(out var hit)?hit.point:cam.position+cam.forward*180;
            direction=(target-origin).normalized;float distance=.9f;
            foreach(var contact in Physics.SphereCastAll(origin,.12f,direction,distance,~0,QueryTriggerInteraction.Ignore))
                if(contact.collider.GetComponentInParent<Combatant>()!=this)distance=Mathf.Min(distance,Mathf.Max(0,contact.distance-.03f));
            spawn=origin+direction*distance;
            foreach(var col in Physics.OverlapSphere(spawn,.11f,~0,QueryTriggerInteraction.Ignore))if(col.GetComponentInParent<Combatant>()!=this){StormGame.I.Toast("投掷位置被挡住，请稍微后退");return false;}
            return true;
        }
        bool ReleaseGrenade()
        {
            if(!GrenadeReleasePoint(out var spawn,out var direction))return false;
            protectedUntil=0;Grenade.Spawn(this,spawn,direction*20+Vector3.up*5);
            grenades--;StormFX.I.ItemCue(3);return true;
        }
        bool EquipmentAim(out RaycastHit nearest)
        {
            var cam=StormGame.I.cam.transform;nearest=default;float distance=180;bool found=false;
            foreach(var hit in Physics.RaycastAll(cam.position,cam.forward,180,~0,QueryTriggerInteraction.Ignore))
                if(hit.collider.GetComponentInParent<Combatant>()!=this&&!hit.collider.GetComponent<Grenade>()&&hit.distance<distance){nearest=hit;distance=hit.distance;found=true;}
            return found;
        }
        void LateUpdate()
        {
            if(NetworkSession.Waiting)return;
            if(!NetworkSession.ShouldSimulate(this))return;
            using(NetworkSession.Scope(this))PresentNetworkPlayer();
            if(NetworkSession.Active&&!NetworkSession.IsLocal(this)&&!dead)PresentNetworkRemote(false);
        }
        void PresentNetworkPlayer()
        {
            var g=StormGame.I;if(dead||!g.InMatch||g.paused){nearby=null;return;}
            var cam=g.cam;if(vehicle){HideHeldWeapons();vehicle.PoseOccupant(this);PresentWorldBody(true);vehicle.FollowCamera(cam,yaw,pitch);return;}Quaternion rot=Quaternion.Euler(pitch,yaw,0);Vector3 eye=StanceCameraAnchor(Time.deltaTime);Vector3 position=eye;
            bool renderThird=thirdPerson&&!IsScoped;
            if(renderThird){Vector3 offset=rot*(deployment==DeploymentStage.Aboard?new Vector3(.35f,.25f,-1.4f):new Vector3(.75f,.25f,-3.5f));float distance=ThirdPersonDistance(eye,offset);
                // Retract immediately for walls, recover smoothly when the obstruction clears.
                if(cameraDistance<0||distance<cameraDistance)cameraDistance=distance;else cameraDistance=Mathf.Lerp(cameraDistance,distance,1-Mathf.Exp(-8*Time.deltaTime));
                position+=offset.normalized*cameraDistance;
            }else cameraDistance=-1;
            if(deployment==DeploymentStage.Aboard&&g.flight){var cabin=g.flight.aircraft;Vector3 local=cabin.InverseTransformPoint(position);local.x=Mathf.Clamp(local.x,-3.2f,3.2f);local.y=Mathf.Clamp(local.y,.6f,3.6f);local.z=Mathf.Clamp(local.z,-23,23);position=cabin.TransformPoint(local);}
            Vector3 cameraPosition=position+Random.insideUnitSphere*StormFX.I.shake;
            if(deployment==DeploymentStage.Landed||deployment==DeploymentStage.SpawnIsland)cameraPosition=ConstrainCameraPosition(eye,cameraPosition);
            cam.transform.SetPositionAndRotation(cameraPosition,rot);cam.fieldOfView=Mathf.Lerp(cam.fieldOfView,TargetFieldOfView,1-Mathf.Exp(-12*Time.deltaTime));
            SetPerspective(thirdPerson);viewmodel.gameObject.SetActive(ShowViewWeapon);weaponModel.gameObject.SetActive(HasWeapon);
            // In genuinely confined spaces, never render the inside of our own head or torso.
            if(thirdPerson&&Vector3.Distance(position,eye)<1.05f)PresentWorldBody(false);
            fists.gameObject.SetActive(!thirdPerson&&!HasWeapon&&deployment==DeploymentStage.Landed&&!water.swimming);
            float punch=melee.Active?Mathf.Sin(melee.Animation*Mathf.PI):0;PoseFist(leftFist,true,melee.leftHand?punch:0);PoseFist(rightFist,false,melee.leftHand?0:punch);
            float bob=Mathf.Sin(Time.time*(sprinting?15:10))*Mathf.Min(1,velocity.magnitude/5)*.012f;
            Vector3 target=aiming?new Vector3(0,-.165f,.4f):new Vector3(.25f,-.26f+bob,.5f-recoil);
            viewmodel.localPosition=ReflexADS?new Vector3(0,-EquipmentRules.ReflexHeight(Current)*viewmodel.localScale.y,.34f-recoil*.2f):Vector3.Lerp(viewmodel.localPosition,target,Time.deltaTime*14);
            float reloadTilt=reloadRemaining>0?Mathf.Sin(ReloadFraction*Mathf.PI)*55:0;
            viewmodel.localRotation=ReflexADS?Quaternion.identity:Quaternion.Slerp(viewmodel.localRotation,Quaternion.Euler(reloadTilt+recoil*75,0,sprinting?-18:-reloadTilt*.6f),Time.deltaTime*14);
            RefreshLootFocus();
            if(!g.automated&&Input.GetKeyDown(KeyCode.E))CollectFocusedLoot();
        }
        public float ThirdPersonDistance(Vector3 origin,Vector3 offset)
        {
            float desired=offset.magnitude;Vector3 direction=offset/Mathf.Max(.001f,desired);int count=Physics.SphereCastNonAlloc(origin,.18f,direction,cameraOcclusionHits,desired,~0,QueryTriggerInteraction.Ignore);float nearest=desired;
            var hits=count==cameraOcclusionHits.Length?Physics.SphereCastAll(origin,.18f,direction,desired,~0,QueryTriggerInteraction.Ignore):cameraOcclusionHits;
            if(hits!=cameraOcclusionHits)count=hits.Length;
            for(int i=0;i<count;i++)
            {
                var hit=hits[i];if(!hit.collider)continue;
                if(hit.collider.transform==transform||hit.collider.transform.IsChildOf(transform))continue;
                if(hit.collider.GetComponentInParent<Combatant>()||hit.collider.GetComponentInParent<LootPickup>())continue;
                nearest=Mathf.Min(nearest,Mathf.Max(0,hit.distance-.12f));
            }
            return nearest;
        }
        void BuildFists()
        {
            fists=new GameObject("First person boxing hands").transform;fists.SetParent(StormGame.I.cam.transform,false);
            leftFist=Fist("Left glove",fists);rightFist=Fist("Right glove",fists);
        }
        internal void HideHeldWeapons(){if(viewmodel)viewmodel.gameObject.SetActive(false);if(fists)fists.gameObject.SetActive(false);if(gun)gun.gameObject.SetActive(false);}
        internal void RevealDeathBody(){if(bodyRenderers!=null)PresentWorldBody(true);}
        internal Transform Fist(string name,Transform parent)
        {
            var root=new GameObject(name).transform;root.SetParent(parent,false);var w=IslandWorld.I;
            var mesh=new MeshDraft();mesh.Ellipsoid(Vector3.zero,new Vector3(.075f,.065f,.09f),12,16,0);
            for(int i=0;i<4;i++)mesh.Ellipsoid(new Vector3((i-1.5f)*.035f,.028f,.078f),new Vector3(.019f,.028f,.03f),8,10,0);
            mesh.Ellipsoid(new Vector3(.062f,-.025f,.015f),new Vector3(.025f,.035f,.06f),10,12,0);
            root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh.Finish(name);root.gameObject.AddComponent<MeshRenderer>().sharedMaterial=w.dark;
            var sleeve=MeshPart("Sleeve cuff",PrimitiveType.Capsule,new Vector3(0,-.10f,-.09f),new Vector3(.13f,.15f,.13f),w.metal,root);sleeve.localRotation=Quaternion.Euler(48,0,0);
            for(int i=0;i<3;i++)MeshPart("Glove stitching",PrimitiveType.Cube,new Vector3((i-1)*.035f,.062f,.02f),new Vector3(.008f,.006f,.055f),w.wood,root);
            return root;
        }
        void PoseFist(Transform hand,bool left,float strike)
        {float side=left?-1:1;hand.localPosition=new Vector3(side*Mathf.Lerp(.24f,.06f,strike),Mathf.Lerp(-.26f,-.08f,strike),Mathf.Lerp(.47f,.83f,strike));hand.localRotation=Quaternion.Euler(-12-strike*18,side*12,side*18);}
        void OnDestroy(){if(viewmodel)Destroy(viewmodel.gameObject);if(fists)Destroy(fists.gameObject);}
    }

    public class Grenade : MonoBehaviour
    {
        public static readonly System.Collections.Generic.List<Grenade> Active=new System.Collections.Generic.List<Grenade>();
        public float Remaining=>fuse;
        void OnEnable(){Active.Add(this);}void OnDisable(){Active.Remove(this);}
        public static Grenade Spawn(Combatant actor,Vector3 position,Vector3 velocity)
        {
            var go=new GameObject("Live fragmentation grenade");go.transform.SetParent(StormGame.I.matchRoot);go.transform.position=position;
            var collider=go.AddComponent<SphereCollider>();collider.radius=.1f;ItemUsePresentation.GrenadeModel(go.transform,false);
            foreach(var col in actor.GetComponentsInChildren<Collider>())Physics.IgnoreCollision(collider,col);
            var rb=go.AddComponent<Rigidbody>();rb.mass=.5f;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;rb.linearVelocity=velocity;rb.angularVelocity=actor.transform.right*9;
            var grenade=go.AddComponent<Grenade>();grenade.owner=actor;return grenade;
        }
        public Combatant owner;float fuse=2.2f,trail;
        void Update(){if(!StormGame.I.InMatch){Destroy(gameObject);return;}if(StormGame.I.paused)return;fuse-=Time.deltaTime;trail-=Time.deltaTime;if(trail<=0){trail=.04f;StormFX.I.Burst(transform.position,Color.yellow,1,0,.14f,.3f);}if(fuse<=0){GetComponent<Collider>().enabled=false;StormGame.I.Blast(transform.position,11,140,owner);Destroy(gameObject);}}
    }

    public class LootPickup : MonoBehaviour
    {
        Renderer[] focusRenderers;
        public Renderer[] FocusRenderers=>focusRenderers??(focusRenderers=model?model.GetComponentsInChildren<Renderer>():System.Array.Empty<Renderer>());
        public int rounds=-1,reserveRounds=-1,quantity=1,ammoCount=-1;public Optic attachedOptic;
        public float durability=-1;
        public LootKind kind;public bool taken,available=true,environmental;public LootAnchor anchor;public Transform model;float phase;Vector3 origin;
        public void Setup(LootKind type)
        {
            kind=type;quantity=type==LootKind.Grenade?2:1;origin=transform.position;phase=Random.Range(0,6);
        }
        void BuildVisual()
        {
            LootKind type=kind;var w=IslandWorld.I;
            if(type==LootKind.Bandage||type==LootKind.Medkit)
            {
                model=new GameObject(type==LootKind.Bandage?"Rolled field bandage":"First aid pouch").transform;model.SetParent(transform,false);
                if(type==LootKind.Bandage){var roll=Combatant.MeshPart("White dressing roll",PrimitiveType.Cylinder,new Vector3(0,.12f,0),new Vector3(.22f,.1f,.22f),w.white,model);roll.localRotation=Quaternion.Euler(90,0,0);Combatant.MeshPart("Bandage tab",PrimitiveType.Cube,new Vector3(.1f,.05f,0),new Vector3(.14f,.04f,.18f),w.white,model);}
                else Combatant.MeshPart("Medical pouch",PrimitiveType.Cube,new Vector3(0,.15f,0),new Vector3(.4f,.28f,.3f),w.white,model);
                float top=type==LootKind.Bandage?.235f:.295f;
                Combatant.MeshPart("Red cross horizontal",PrimitiveType.Cube,new Vector3(0,top,0),new Vector3(.15f,.012f,.045f),w.red,model);
                Combatant.MeshPart("Red cross vertical",PrimitiveType.Cube,new Vector3(0,top+.002f,0),new Vector3(.045f,.012f,.15f),w.red,model);
                focusRenderers=null;return;
            }
            if(type==LootKind.NightVision)
            {
                model=new GameObject("Dual tube night vision goggles").transform;model.SetParent(transform,false);
                Combatant.MeshPart("Bridge",PrimitiveType.Cube,new Vector3(0,.15f,0),new Vector3(.32f,.08f,.12f),w.dark,model);
                for(int side=-1;side<=1;side+=2){var tube=Combatant.MeshPart("Intensifier tube",PrimitiveType.Cylinder,new Vector3(side*.12f,.12f,.03f),new Vector3(.15f,.13f,.15f),w.dark,model);tube.localRotation=Quaternion.Euler(90,0,0);var lens=Combatant.MeshPart("Green objective lens",PrimitiveType.Cylinder,new Vector3(side*.12f,.12f,.165f),new Vector3(.12f,.008f,.12f),w.cyan,model);lens.localRotation=Quaternion.Euler(90,0,0);}
                focusRenderers=null;return;
            }
            Material mat=type==LootKind.Upgrade||EquipmentRules.Level(type)==3?w.gold:type==LootKind.Medkit?w.white:type==LootKind.Sniper?w.gold:w.cyan;
            model=Combatant.MeshPart("Grounded supply",PrimitiveType.Cube,Vector3.up*.13f,Weapon.IsAmmo(type)?new Vector3(.5f,.25f,.3f):new Vector3(.4f,.25f,.4f),w.dark,transform);
            Combatant.MeshPart("Supply marking",PrimitiveType.Cube,new Vector3(0,.23f,0),new Vector3(.32f,.04f,.32f),mat,model);
            Combatant.MeshPart("Supply stripe",PrimitiveType.Cube,new Vector3(0,0,-.21f),new Vector3(.08f,.38f,.04f),mat,model);
            if(IsWeapon){Destroy(model.gameObject);model=Combatant.MakeGun(transform,WeaponIndex);Combatant.ConfigureOptic(model,Weapon.All[WeaponIndex],attachedOptic);model.localScale=Vector3.one*.7f;model.localRotation=Quaternion.Euler(0,25,90);model.localPosition=Vector3.up*.065f;}
            focusRenderers=null;
        }
        public void ShowVisual(bool show){if(show&&!model)BuildVisual();foreach(Transform child in transform)if(child.gameObject.activeSelf!=show)child.gameObject.SetActive(show);}
        public string DisplayName=>kind==LootKind.Grenade?"破片手雷 +"+quantity:Rules.LootName(kind)+(Weapon.IsAmmo(kind)&&ammoCount>=0?" +"+ammoCount:"");
        public int AmmoAmount(AmmoType type)=>ammoCount>=0?ammoCount:Weapon.AmmoQuantity(kind,type);
        public int WeaponIndex=>Weapon.FromLoot(kind);
        public bool IsWeapon=>WeaponIndex>=0;
        public bool IsAmmoFor(int index)=>Weapon.IsAmmo(kind)&&Weapon.AmmoQuantity(kind,Weapon.All[index].ammunition)>0;
        public bool CanCollect(Combatant actor,Vector3? surface=null)
        {
            if(!actor||actor.dead||!actor.gameObject.activeInHierarchy||!StormGame.I.InMatch||StormGame.I.paused||actor.water.swimming||actor.deployment!=DeploymentStage.Landed||taken||!available||(actor.transform.position-transform.position).sqrMagnitude>3.2f*3.2f)return false;
            if(actor is PlayerAgent player&&(player.vehicle||player.Vaulting))return false;
            Vector3 end=surface??transform.position+Vector3.up*.25f,ray=end-actor.Eye;
            // Imported head bones may sit outside the controller capsule. Ignore the owner,
            // while retaining every wall, floor, furnishing and other actor as an obstruction.
            foreach(var hit in Physics.RaycastAll(actor.Eye,ray.normalized,ray.magnitude,~0,QueryTriggerInteraction.Ignore))
                if(hit.distance<ray.magnitude-.015f&&hit.collider.GetComponentInParent<Combatant>()!=actor&&hit.collider.GetComponentInParent<LootPickup>()!=this)return false;
            return true;
        }
        public bool CanAccept(Combatant actor)
        {
            if(kind==LootKind.NightVision)return !actor.hasNightVision;
            if(kind==LootKind.RetiredStrike)return false;
            if(EquipmentRules.IsProtection(kind))return actor.CanEquipProtection(kind,durability);
            if(actor is BotAgent bot)return bot.WantsLoot(this);
            return true;
        }
        public bool Collect(BotAgent bot)
        {
            if(!CanCollect(bot)||!CanAccept(bot))return false;
            if(kind==LootKind.NightVision)bot.hasNightVision=true;
            else if(EquipmentRules.IsProtection(kind)){if(!bot.EquipProtection(kind,durability))return false;}
            else if(EquipmentRules.IsOptic(kind)){if(!bot.EquipOptic(EquipmentRules.Scope(kind)))return false;if(quantity>1){quantity--;bot.pickups++;return true;}}
            else if(IsWeapon){bot.AcquireWeapon(WeaponIndex,rounds,reserveRounds);if(attachedOptic!=Optic.None){if(bot.CanEquipOptic(attachedOptic))bot.EquipOptic(attachedOptic);else StormGame.I.SpawnLoot(transform.position,EquipmentRules.ScopeLoot(attachedOptic));}}
            else if(bot.HasWeapon&&IsAmmoFor(bot.weaponType))bot.reserve+=AmmoAmount(Weapon.All[bot.weaponType].ammunition);
            else if(kind==LootKind.Shield)bot.cells++;
            else if(kind==LootKind.Medkit)bot.medkits++;
            else if(kind==LootKind.Bandage)bot.bandages++;
            else if(kind==LootKind.Grenade)bot.CollectGrenades(Mathf.Max(1,quantity));
            else return false;
            taken=true;gameObject.SetActive(false);bot.pickups++;return true;
        }
        public string AcceptanceFailure(Combatant actor)
        {
            if(kind==LootKind.NightVision)return "已携带夜视仪，无需重复拾取";
            if(EquipmentRules.IsProtection(kind))return "无法拾取：已装备同等或更好的"+(EquipmentRules.IsHelmet(kind)?"头盔":"防弹衣");
            return "此物品当前不可拾取";
        }
        public bool Collect(PlayerAgent p,Vector3? surface=null)
        {
            if(NetworkSession.Replica)return false;
            if(!CanCollect(p,surface)){StormGame.I.Toast(taken||!available?"该物资已被拾取":Vector3.Distance(p.transform.position,transform.position)>3.2f?"距离太远，请靠近物资":"无法拾取：有遮挡或当前动作不允许");return false;}
            if(!CanAccept(p)){StormGame.I.Toast(AcceptanceFailure(p));return false;}
            if(kind==LootKind.NightVision){p.hasNightVision=true;StormGame.I.SetNightVision(true);}
            else if(EquipmentRules.IsProtection(kind)){if(!p.EquipProtection(kind,durability))return false;}
            else if(EquipmentRules.IsOptic(kind))p.AcquireOptic(EquipmentRules.Scope(kind),Mathf.Max(1,quantity));
            else if(IsWeapon)
            {
                p.AcquireWeapon(this);
            }
            else if(Weapon.IsAmmo(kind))
            {for(int i=0;i<p.reserves.Length;i++)if(Weapon.AmmoQuantity(kind,(AmmoType)i)>0)p.reserves[i]+=AmmoAmount((AmmoType)i);}
            else switch(kind)
            {
                case LootKind.Medkit:p.medkits++;break;case LootKind.Bandage:p.bandages++;break;case LootKind.Shield:p.cells++;break;
                case LootKind.Upgrade:if(StormGame.I.difficulty!=0||p.upgrade>=3){p.cells++;}else p.upgrade++;break;
                case LootKind.Grenade:p.grenades+=Mathf.Max(1,quantity);break;
                default:return false;
            }
            taken=true;StormGame.I.Toast("已获得 "+DisplayName+(EquipmentRules.IsOptic(kind)&&p.HasWeapon&&!EquipmentRules.Compatible(p.Current,EquipmentRules.Scope(kind))?"（已存放，当前枪械不兼容）":""));StormFX.I.Pickup(transform.position);StormFX.I.Burst(transform.position,Color.cyan,20,2,.16f,.4f);gameObject.SetActive(false);return true;
        }
    }
}
