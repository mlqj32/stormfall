using UnityEngine;
using VRM;
using System.Linq;

namespace Stormfall
{
    // A translating, non-rotating spring frame keeps gentle turn inertia without
    // leaving particles behind when aircraft/teleports move the entire actor.
    [DefaultExecutionOrder(10900)]
    public sealed class LuoWeiHairMotion : MonoBehaviour
    {
        Combatant owner;Transform center;Vector3 previousPosition,filteredVelocity;
        Quaternion previousRotation,centerRotation;
        Transform ground;readonly RaycastHit[] groundHits=new RaycastHit[12];
        const float FloorRadius=20;
        public Transform Center=>center;
        public static LuoWeiHairMotion Attach(Combatant actor)
        {
            if(!actor.visual.Find("LuoWei_UserProvided"))return null;
            var motion=actor.GetComponent<LuoWeiHairMotion>();if(motion)return motion;
            motion=actor.gameObject.AddComponent<LuoWeiHairMotion>();motion.owner=actor;
            motion.center=new GameObject("LuoWei hair motion frame").transform;motion.center.SetParent(actor.transform,false);
            motion.previousPosition=actor.transform.position;motion.previousRotation=actor.transform.rotation;
            motion.centerRotation=actor.transform.rotation;motion.center.SetPositionAndRotation(motion.previousPosition,motion.centerRotation);
            // This custom FBX omits leaf bones. Its last hair segment is 0.130
            // source units, following a 0.115-unit segment; VRM's generic 7 cm
            // virtual tail is too short to represent these long skinned tips.
            foreach(string name in new[]{"HairLeft2","HairRight2","HairBack2"})
            {
                var leaf=actor.visual.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name==name);
                if(!leaf||leaf.childCount!=0)continue;
                var tip=new GameObject("LuoWei hair tip").transform;tip.SetParent(leaf,false);
                tip.localPosition=leaf.InverseTransformVector(leaf.position-leaf.parent.position)*(.130f/.115f);
            }
            motion.ground=new GameObject("LuoWei hair floor guard").transform;motion.ground.SetParent(actor.transform,false);
            motion.ground.position=actor.transform.position+Vector3.down*100;
            var group=motion.ground.gameObject.AddComponent<VRMSpringBoneColliderGroup>();
            group.Colliders=new[]{new VRMSpringBoneColliderGroup.SphereCollider{Radius=FloorRadius,Offset=Vector3.zero}};
            foreach(var spring in actor.visual.GetComponentsInChildren<VRMSpringBone>())
                spring.ColliderGroups=(spring.ColliderGroups??new VRMSpringBoneColliderGroup[0]).Concat(new[]{group}).ToArray();
            return motion;
        }
        public void Step(float dt)
        {
            if(!owner||!center)return;
            var position=owner.transform.position;var rotation=owner.transform.rotation;var delta=position-previousPosition;
            // Snap changes are transports, not forces on a hairstyle. Ordinary
            // movement has only a bounded 6 cm response, with no cumulative lag.
            bool transported=dt<=0||dt>.15f||delta.sqrMagnitude>9||Quaternion.Angle(previousRotation,rotation)>45;
            if(transported)
            {filteredVelocity=Vector3.zero;centerRotation=rotation*Quaternion.Inverse(previousRotation)*centerRotation;}
            else filteredVelocity=Vector3.Lerp(filteredVelocity,Vector3.ClampMagnitude(delta/dt,10),1-Mathf.Exp(-12*dt));
            center.SetPositionAndRotation(position-filteredVelocity*.006f,centerRotation);
            // The large sphere approximates a local floor; its top is disabled
            // below the actor when no nearby real surface was found (air/water).
            float best=float.PositiveInfinity;Vector3 floor=position+Vector3.down*100;
            int count=Physics.RaycastNonAlloc(position+Vector3.up*.45f,Vector3.down,groundHits,1.2f,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var hit=groundHits[i];if(hit.normal.y<.6f||hit.collider.GetComponentInParent<Combatant>()||hit.distance>=best)continue;
                // The three guides represent wide skinned sheets, whose outer
                // vertices reach ~18 cm below a bent guide. Reserve that width,
                // rather than testing only the 2.5 cm spring particle radius.
                best=hit.distance;floor=new Vector3(position.x,hit.point.y+.25f-FloorRadius,position.z);
            }
            ground.SetPositionAndRotation(floor,Quaternion.identity);
            previousPosition=position;previousRotation=rotation;
        }
        void LateUpdate(){var game=StormGame.I;if(!game||!game.paused)Step(Time.deltaTime);}
    }
}
