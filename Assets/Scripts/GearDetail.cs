using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    public static class GearDetail
    {
        static Mesh bevel,mechanical;
        public static Mesh Bevel
        {
            get
            {
                if(bevel)return bevel;var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();float[] steps={-.5f,-.46f,-.42f,.42f,.46f,.5f};
                for(int face=0;face<6;face++){
                    Quaternion q=face==0?Quaternion.identity:face==1?Quaternion.Euler(0,180,0):face==2?Quaternion.Euler(0,90,0):face==3?Quaternion.Euler(0,-90,0):face==4?Quaternion.Euler(90,0,0):Quaternion.Euler(-90,0,0);
                    int offset=vertices.Count;for(int y=0;y<6;y++)for(int x=0;x<6;x++){Vector3 p=new Vector3(steps[x],steps[y],-.5f),inner=new Vector3(Mathf.Clamp(p.x,-.42f,.42f),Mathf.Clamp(p.y,-.42f,.42f),-.42f),n=(p-inner).normalized;vertices.Add(q*(inner+n*.08f));normals.Add(q*n);uv.Add(new Vector2(steps[x]+.5f,steps[y]+.5f));if(x<5&&y<5){int k=offset+y*6+x;triangles.AddRange(new[]{k,k+6,k+1,k+1,k+6,k+7});}}
                }
                bevel=new Mesh{name="Machined bevel cube / 216 vertices"};bevel.SetVertices(vertices);bevel.SetNormals(normals);bevel.SetUVs(0,uv);bevel.SetTriangles(triangles,0);bevel.RecalculateBounds();return bevel;
            }
        }
        static void Box(Transform root,string n,Vector3 p,Vector3 s,Material m){Combatant.MeshPart(n,PrimitiveType.Cube,p,s,m,root);}
        public static void Operator(Transform root)
        {
            var w=IslandWorld.I;
            for(int side=-1;side<=1;side+=2){Box(root,"Chest harness strap",new Vector3(side*.21f,1.25f,.275f),new Vector3(.055f,.41f,.035f),w.wood);Box(root,"Harness buckle",new Vector3(side*.21f,1.38f,.30f),new Vector3(.073f,.06f,.025f),w.metal);
                for(int j=0;j<4;j++)Box(root,"MOLLE webbing",new Vector3(side*.14f,1.02f+j*.055f,.36f),new Vector3(.16f,.025f,.022f),w.wood);
                Box(root,"Hip utility pouch",new Vector3(side*.30f,.85f,0),new Vector3(.13f,.22f,.23f),w.wood);
                for(int j=0;j<3;j++)Box(root,"Armour layered vent",new Vector3(side*.30f,1.4f-j*.05f,.16f),new Vector3(.16f,.025f,.035f),w.dark);
                Box(root,"Helmet accessory rail",new Vector3(side*.23f,1.72f,0),new Vector3(.025f,.07f,.26f),w.dark);
            }
            Box(root,"Ballistic chest panel",new Vector3(0,1.3f,.27f),new Vector3(.29f,.19f,.045f),w.dark);
            Box(root,"Rear pack seam",new Vector3(0,1.17f,-.36f),new Vector3(.025f,.4f,.025f),w.wood);
            Box(root,"Pack lower roll",new Vector3(0,.98f,-.38f),new Vector3(.44f,.13f,.13f),w.wood);
        }
        public static void Weapon(Transform root,int type)
        {
            var w=IslandWorld.I;var mechanics=new MeshDraft();
            // Functional-looking mechanical details in true weapon dimensions.
            for(int side=-1;side<=1;side+=2){for(int pin=0;pin<3;pin++){float z=-.08f+pin*.13f;mechanics.Beam(new Vector3(side*.081f,-.02f,z),new Vector3(side*.09f,-.02f,z),.014f,10);}
                Box(root,"Receiver machined side plate",new Vector3(side*.082f,.025f,.08f),new Vector3(.012f,.09f,.25f),w.metal);
                if(Stormfall.Weapon.All[type].category!=WeaponClass.LMG&&Stormfall.Weapon.All[type].category!=WeaponClass.Sniper&&type!=12&&type<14)Box(root,"Magazine raised rib",new Vector3(side*.053f,-.22f,.1f),new Vector3(.012f,.21f,.055f),w.metal);
            }
            Box(root,"Ejection port",new Vector3(.092f,.045f,.13f),new Vector3(.005f,.045f,.12f),w.dark);
            Box(root,"Charging handle",new Vector3(.12f,.07f,-.07f),new Vector3(.075f,.035f,.055f),w.metal);
            for(int i=0;i<5;i++)Box(root,"Stock buttpad rib",new Vector3(0,-.09f+i*.04f,-.445f),new Vector3(.13f,.02f,.03f),w.dark);
            mechanics.Beam(new Vector3(-.045f,-.11f,-.13f),new Vector3(-.045f,-.27f,-.03f),.012f,8);
            mechanics.Beam(new Vector3(-.045f,-.27f,-.03f),new Vector3(-.045f,-.12f,.04f),.012f,8);
            mechanics.Beam(new Vector3(-.045f,-.12f,-.05f),new Vector3(-.045f,-.20f,-.03f),.013f,8);
            var go=new GameObject("Trigger guard / receiver pins");go.transform.SetParent(root,false);if(!mechanical)mechanical=mechanics.Finish("Precision mechanical components");go.AddComponent<MeshFilter>().sharedMesh=mechanical;go.AddComponent<MeshRenderer>().sharedMaterial=w.metal;
        }
    }
}
