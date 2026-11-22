using UnityEngine;

namespace Stormfall
{
    // Eight light cloth panels follow nearby thighs with bounded rotation.
    // This is local to LuoWei; the shared humanoid animation layer is unchanged.
    [DefaultExecutionOrder(11010)]
    public sealed class LuoWeiSkirtMotion : MonoBehaviour
    {
        public Transform hips,leftThigh,leftKnee,rightThigh,rightKnee;
        public Transform[] panels;
        public Quaternion[] rest;
        public void Evaluate()
        {
            if(!hips||panels==null||rest==null)return;
            Vector3 left=hips.InverseTransformDirection(leftKnee.position-leftThigh.position).normalized;
            Vector3 right=hips.InverseTransformDirection(rightKnee.position-rightThigh.position).normalized;
            // FBX/Unity conversion mirrors X. Use the actual thigh anchors,
            // rather than assuming positive X is the model's left leg.
            float leftX=hips.InverseTransformPoint(leftThigh.position).x;
            float rightX=hips.InverseTransformPoint(rightThigh.position).x;
            float leftLift=Mathf.Clamp(Mathf.Atan2(left.z,-left.y)*Mathf.Rad2Deg,-18,95);
            float rightLift=Mathf.Clamp(Mathf.Atan2(right.z,-right.y)*Mathf.Rad2Deg,-18,95);
            for(int i=0;i<panels.Length;i++)
            {
                var panel=panels[i];if(!panel)continue;
                Vector3 p=panel.localPosition;
                bool followsLeft=Mathf.Abs(p.x-leftX)<Mathf.Abs(p.x-rightX);
                Vector3 leg=followsLeft?left:right;
                float front=Mathf.Clamp01(p.z/.10f+.5f);
                float lift=followsLeft?leftLift:rightLift;
                // The central front panel spans both thighs: clear whichever
                // thigh rises, instead of alternating the covered side.
                float center=1-Mathf.Clamp01(Mathf.Abs(p.x)/.10f);
                lift=Mathf.Lerp(lift,Mathf.Max(leftLift,rightLift),center*front);
                float spread=Mathf.Clamp(Mathf.Atan2(leg.x,-leg.y)*Mathf.Rad2Deg,-20,20);
                panel.localRotation=rest[i]*Quaternion.Euler(-lift*front*.72f,0,spread*.45f);
            }
        }
        void LateUpdate()=>Evaluate();
    }
}
