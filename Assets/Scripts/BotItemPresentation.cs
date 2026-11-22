using UnityEngine;

namespace Stormfall
{
    [DefaultExecutionOrder(150)]
    public sealed class BotItemPresentation : MonoBehaviour
    {
        public BotAgent owner;
        Transform[] props=new Transform[3];Transform grenadePin;AudioSource loop;int previous=-1;
        Transform Prop(int kind)
        {
            if(props[kind])return props[kind];var w=IslandWorld.I;
            var root=new GameObject("AI held "+kind).transform;root.SetParent(transform,false);
            if(kind==2)grenadePin=ItemUsePresentation.GrenadeModel(root,true);
            else if(kind==0)
            {
                Combatant.MeshPart("Medical pouch",PrimitiveType.Cube,Vector3.zero,new Vector3(.17f,.13f,.07f),w.white,root);
                Combatant.MeshPart("Cross horizontal",PrimitiveType.Cube,new Vector3(0,0,-.04f),new Vector3(.1f,.025f,.01f),w.red,root);
                Combatant.MeshPart("Cross vertical",PrimitiveType.Cube,new Vector3(0,0,-.04f),new Vector3(.025f,.09f,.01f),w.red,root);
            }
            else Combatant.MeshPart("Shield cell",PrimitiveType.Cylinder,Vector3.zero,new Vector3(.11f,.11f,.11f),w.cyan,root);
            return props[kind]=root;
        }
        void LateUpdate()
        {
            var g=StormGame.I;if(!owner||!g)return;
            int kind=owner.enabled&&!owner.dead&&g.InMatch?owner.ItemKind:-1;
            if(g.paused){if(loop&&loop.isPlaying)loop.Pause();return;}
            if(kind!=previous)
            {
                if(loop)loop.Stop();previous=kind;
                if(kind>=0&&kind<2)
                {
                    if(!loop){loop=gameObject.AddComponent<AudioSource>();loop.playOnAwake=false;loop.loop=true;loop.spatialBlend=1;loop.rolloffMode=AudioRolloffMode.Linear;loop.minDistance=1;loop.maxDistance=18;loop.volume=.18f;}
                    loop.clip=StormFX.I.TreatmentLoop(kind==1);loop.Play();
                }
            }
            if(kind>=0&&kind<2&&loop&&!loop.isPlaying)loop.UnPause();
            if(owner.gun)owner.gun.gameObject.SetActive(owner.HasWeapon&&kind<0&&!owner.dead&&!owner.Driving);
            if(owner.Driving){owner.CharacterRig?.DrivingPose();foreach(var prop in props)if(prop)prop.gameObject.SetActive(false);return;}
            bool visible=kind>=0&&PresentationVisible(g.cam);
            foreach(var prop in props)if(prop)prop.gameObject.SetActive(false);
            if(!visible||owner.CharacterRig==null)return;
            owner.CharacterRig?.EquipmentPose(kind,owner.ItemProgress);
            if(owner.ThrowReleased)return;
            var held=Prop(kind);held.gameObject.SetActive(true);var hand=owner.CharacterRig.RightHand;
            held.position=hand.position+owner.transform.forward*.04f;held.rotation=owner.transform.rotation;
            if(kind==2&&grenadePin)
            {
                float progress=owner.ItemProgress,pull=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,.28f,progress));
                grenadePin.localPosition=new Vector3(-.055f,.1f,0);
                grenadePin.position=Vector3.Lerp(grenadePin.position,owner.CharacterRig.LeftHand.position+owner.transform.forward*.035f,pull);
                grenadePin.gameObject.SetActive(progress<.35f);
            }
        }
        bool PresentationVisible(Camera camera)
        {
            if(!camera)return false;
            float distance=Vector3.Distance(camera.transform.position,transform.position);
            if(distance<110)return true;
            Vector3 screen=camera.WorldToViewportPoint(owner.Eye);
            if(screen.z<=0||screen.x<-.1f||screen.x>1.1f||screen.y<-.1f||screen.y>1.1f)return false;
            // A magnified distant operator still needs a visible wind-up and hand prop.
            float pixels=camera.orthographic?1.8f*camera.pixelHeight/(2*camera.orthographicSize):1.8f*camera.pixelHeight/(2*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f)*Mathf.Max(1,distance));
            return pixels>=32;
        }
        void OnDisable(){if(loop)loop.Stop();foreach(var prop in props)if(prop)prop.gameObject.SetActive(false);previous=-1;}
    }
}
