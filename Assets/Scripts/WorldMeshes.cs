using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    // Mesh construction uses metre units and shared, reusable models, not scaled scenery.
    public sealed class MeshDraft
    {
        readonly List<Vector3> vertices=new List<Vector3>(),normals=new List<Vector3>();
        readonly List<Vector2> uv=new List<Vector2>();
        readonly List<int> triangles=new List<int>();
        readonly bool closedBeams;
        public MeshDraft(bool closedBeams=false){this.closedBeams=closedBeams;}
        public void Triangle(Vector3 a,Vector3 b,Vector3 c)
        {
            int k=vertices.Count;Vector3 n=Vector3.Cross(b-a,c-a).normalized;
            vertices.AddRange(new[]{a,b,c});normals.AddRange(new[]{n,n,n});uv.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.up});triangles.AddRange(new[]{k,k+1,k+2});
        }
        public void GroundTriangle(Vector3 a,Vector3 b,Vector3 c)
        {
            if(Vector3.Cross(b-a,c-a).y<0){var temp=b;b=c;c=temp;}
            int k=vertices.Count;Vector3 n=Vector3.Cross(b-a,c-a).normalized;
            vertices.AddRange(new[]{a,b,c});normals.AddRange(new[]{n,n,n});
            uv.AddRange(new[]{new Vector2(a.x,a.z),new Vector2(b.x,b.z),new Vector2(c.x,c.z)});triangles.AddRange(new[]{k,k+1,k+2});
        }
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float scale=1)
        {
            int k=vertices.Count;Vector3 n=Vector3.Cross(b-a,c-a).normalized;
            vertices.AddRange(new[]{a,b,c,d});normals.AddRange(new[]{n,n,n,n});
            uv.AddRange(new[]{Vector2.zero,new Vector2(Vector3.Distance(a,b)*scale,0),new Vector2(Vector3.Distance(a,b)*scale,Vector3.Distance(b,c)*scale),new Vector2(0,Vector3.Distance(a,d)*scale)});
            triangles.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
        }
        public void Box(Vector3 p,Vector3 size,Quaternion rotation=default)
        {
            if(rotation==default)rotation=Quaternion.identity;
            Vector3 x=rotation*Vector3.right*size.x*.5f,y=rotation*Vector3.up*size.y*.5f,z=rotation*Vector3.forward*size.z*.5f;
            Quad(p-x-y-z,p-x+y-z,p+x+y-z,p+x-y-z);Quad(p+x-y+z,p+x+y+z,p-x+y+z,p-x-y+z);
            Quad(p-x-y+z,p-x+y+z,p-x+y-z,p-x-y-z);Quad(p+x-y-z,p+x+y-z,p+x+y+z,p+x-y+z);
            Quad(p-x+y-z,p-x+y+z,p+x+y+z,p+x+y-z);Quad(p-x-y+z,p-x-y-z,p+x-y-z,p+x-y+z);
        }
        public void Beam(Vector3 a,Vector3 b,float r,int sides=10,float endRadius=-1)
        {
            if(endRadius<0)endRadius=r;Vector3 dir=(b-a).normalized;Vector3 x=Vector3.Cross(dir,Mathf.Abs(dir.y)>.95f?Vector3.right:Vector3.up).normalized;
            Vector3 z=Vector3.Cross(x,dir);for(int i=0;i<sides;i++){float t=i*Mathf.PI*2/sides,t2=(i+1)*Mathf.PI*2/sides;
            Vector3 u=x*Mathf.Cos(t)+z*Mathf.Sin(t),v=x*Mathf.Cos(t2)+z*Mathf.Sin(t2);Quad(a+u*r,b+u*endRadius,b+v*endRadius,a+v*r);if(closedBeams){Triangle(a,a+u*r,a+v*r);Triangle(b,b+v*endRadius,b+u*endRadius);}}
        }
        public void Ellipsoid(Vector3 p,Vector3 scale,int rings=8,int sides=12,float rough=0)
        {
            for(int y=0;y<rings;y++)for(int x=0;x<sides;x++){
                Vector3[] q=new Vector3[4];int[] xx={x,x,x+1,x+1},yy={y,y+1,y+1,y};
                for(int j=0;j<4;j++){float a=xx[j]*2*Mathf.PI/sides,b=yy[j]*Mathf.PI/rings;Vector3 n=new Vector3(Mathf.Sin(b)*Mathf.Cos(a),Mathf.Cos(b),Mathf.Sin(b)*Mathf.Sin(a));float f=1+rough*(Mathf.PerlinNoise(n.x*3+11,n.z*3+n.y*4+9)-.5f);q[j]=p+Vector3.Scale(n,scale)*f;}
                Quad(q[0],q[3],q[2],q[1]);
                int[] order={0,3,2,1};for(int j=0;j<4;j++){Vector3 v=q[order[j]]-p;normals[normals.Count-4+j]=new Vector3(v.x/(scale.x*scale.x),v.y/(scale.y*scale.y),v.z/(scale.z*scale.z)).normalized;}
            }
        }
        public void Leaf(Vector3 center,Vector3 side,Vector3 up)
        {
            int k=vertices.Count;vertices.AddRange(new[]{center-side-up,center-side+up,center+side+up,center+side-up});
            Vector3 n=Vector3.Cross(up,side).normalized;normals.AddRange(new[]{n,n,n,n});uv.AddRange(new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)});
            triangles.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
        }
        public Mesh Finish(string name)
        {var m=new Mesh{name=name,indexFormat=IndexFormat.UInt32};m.SetVertices(vertices);m.SetNormals(normals);m.SetUVs(0,uv);m.SetTriangles(triangles,0);m.RecalculateBounds();m.RecalculateTangents();return m;}
    }

    public sealed class BuildingModel
    {
        public Mesh[] near,medium,far;public Bounds[] collision;public Vector3[] loot;public WindowOpening[] windows;
        public float height;public int triangles;
    }

    public static class Architecture
    {
        // Material slots: plaster, brick, stone trim, timber, tile, metal, glass, interior.
        public static BuildingModel Build(int variant,int biome=0)
        {
            bool apartment=variant==2||variant==5,warehouse=variant==3;int floors=apartment?3:variant==1||variant==4?2:1;
            float w=warehouse?21:apartment?17:13,d=warehouse?15:12,h=floors*3.25f;
            var mesh=new MeshDraft[8];for(int i=0;i<mesh.Length;i++)mesh[i]=new MeshDraft();
            var distant=new MeshDraft[8];for(int i=0;i<8;i++)distant[i]=new MeshDraft();
            var cols=new List<Bounds>();var loot=new List<Vector3>();var windows=new List<WindowOpening>();
            System.Action<int,Vector3,Vector3,bool> box=(m,p,s,col)=>{mesh[m].Box(p,s);if(col)cols.Add(new Bounds(p,s));};
            box(2,new Vector3(0,.1f,0),new Vector3(w+.5f,.2f,d+.5f),true);
            distant[2].Box(new Vector3(0,.1f,0),new Vector3(w+.5f,.2f,d+.5f));
            for(int floor=0;floor<floors;floor++)
            {
                float y=floor*3.25f;
                if(floor>0)distant[7].Box(new Vector3(0,y,0),new Vector3(w,.18f,d));
                if(floor>0){ // Leave a stairwell along the left wall.
                    box(7,new Vector3(1,y,0),new Vector3(w-2,.18f,d),true);
                    box(7,new Vector3(-w/2+1,y,d/2-1.5f),new Vector3(2,.18f,3),true);
                }
                for(int side=0;side<4;side++)
                {
                    bool front=side==0;float length=side<2?w:d;int bays=Mathf.RoundToInt(length/3.4f);float bay=length/bays;
                    for(int b=0;b<bays;b++)
                    {
                        float along=-length/2+(b+.5f)*bay;bool door=front&&b==bays/2&&(floor==0||apartment);
                        float opening=door?1.65f:1.5f,baseY=door?0:1.05f,topY=door?2.55f:2.45f;
                        // Local facade coordinates: along X, thickness Z; then rotate to each side.
                        Quaternion rot=Quaternion.Euler(0,side==0?0:side==1?180:side==2?90:-90,0);
                        Vector3 origin=new Vector3(0,y,0)+rot*new Vector3(0,0,-(side<2?d:w)/2);
                        System.Action<int,float,float,float,float,float,bool> piece=(mat,xx,yy,ww,hh,depth,collision)=>{
                            Vector3 p=origin+rot*new Vector3(xx,yy,-.02f);Vector3 sz=new Vector3(ww,hh,depth);mesh[mat].Box(p,sz,rot);
                            // Preserve real facade openings and trim; omit individual shutters and slats.
                            if(collision||mat==2){
                                Vector3 a=p+rot*new Vector3(-ww/2,-hh/2,-depth/2),b=p+rot*new Vector3(-ww/2,hh/2,-depth/2),c=p+rot*new Vector3(ww/2,hh/2,-depth/2),d=p+rot*new Vector3(ww/2,-hh/2,-depth/2);
                                distant[mat].Quad(a,b,c,d);
                            }else if(mat==3&&depth<.2f)distant[mat].Box(p,sz,rot);
                            if(collision)cols.Add(new Bounds(p,side<2?sz:new Vector3(depth,hh,ww)));};
                        piece(floor==0?1:0,along-bay/2+(bay-opening)/4,1.625f,(bay-opening)/2,3.25f,.32f,true);
                        piece(floor==0?1:0,along+bay/2-(bay-opening)/4,1.625f,(bay-opening)/2,3.25f,.32f,true);
                        if(!door){piece(floor==0?1:0,along,baseY/2,opening,baseY,.32f,true);windows.Add(new WindowOpening{ sill=origin+rot*new Vector3(along,baseY,-.02f),outward=rot*Vector3.back });}
                        piece(floor==0?1:0,along,(topY+3.25f)/2,opening,3.25f-topY,.32f,true);
                        piece(2,along,topY+.08f,opening+.28f,.15f,.5f,false);
                        // The old sill top coincided exactly with the wall's top face.
                        // A real 25 mm lip removes depth fighting at every window/LOD.
                        if(!door){piece(2,along,baseY-.035f,opening+.32f,.12f,.65f,false);
                            // Open windows with real thin frames and separate shutters; bullets pass through the opening.
                            for(int edge=-1;edge<=1;edge+=2)piece(3,along+edge*opening*.48f,(baseY+topY)/2,.055f,topY-baseY,.12f,false);
                            piece(3,along,topY-.025f,opening*.96f-.055f,.05f,.12f,false);
                            if(biome!=3)for(int edge=-1;edge<=1;edge+=2){piece(3,along+edge*(opening/2+.3f),1.75f,.42f,1.38f,.47f,false);
                                for(int slat=0;slat<10;slat++)piece(5,along+edge*(opening/2+.3f),1.15f+slat*.125f,.36f,.025f,.5f,false);}
                        }
                    }
                    Quaternion trimRot=Quaternion.Euler(0,side==0?0:side==1?180:side==2?90:-90,0);
                    mesh[2].Box(new Vector3(0,y+.24f,0)+trimRot*new Vector3(0,0,-(side<2?d:w)/2-.12f),new Vector3(length+.08f,.28f,.14f),trimRot);
                    mesh[2].Box(new Vector3(0,y+3.15f,0)+trimRot*new Vector3(0,0,-(side<2?d:w)/2-.18f),new Vector3(length+(side<2?.06f:.4f),.14f,.3f),trimRot);
                }
                if(floor<floors-1)
                { // Thin treads keep a full flight of headroom below the next storey's stairs.
                 for(int s=0;s<18;s++){float top=y+(s+1)*3.25f/18;box(7,new Vector3(-w/2+1,top-.09f,-d/2+.6f+s*.48f),new Vector3(1.7f,.18f,.49f),true);}
                 mesh[5].Beam(new Vector3(-w/2+1.9f,y+1,-d/2+.6f),new Vector3(-w/2+1.9f,y+4.2f,2.8f),.035f);}
                if(apartment&&floor>0)
                {distant[2].Box(new Vector3(2,y-.08f,-d/2-1.2f),new Vector3(7,.2f,2.4f));box(2,new Vector3(2,y-.08f,-d/2-1.2f),new Vector3(7,.2f,2.4f),true);
                 box(5,new Vector3(2,y+1,-d/2-2.3f),new Vector3(7,.06f,.06f),true);
                 for(int i=0;i<22;i++)mesh[5].Beam(new Vector3(-1.5f+i/3f,y,-d/2-2.3f),new Vector3(-1.5f+i/3f,y+1,-d/2-2.3f),.024f,6);
                 for(int s=-1;s<=1;s+=2)box(5,new Vector3(2+s*3.5f,y+.5f,-d/2-1.2f),new Vector3(.07f,1,2.4f),true);}
                // Furnished rooms, with clear circulation between doors and stairs.
                box(3,new Vector3(2,y+.8f,2),new Vector3(2.6f,.12f,1.3f),true);
                for(int sx=-1;sx<=1;sx+=2)for(int sz=-1;sz<=1;sz+=2)mesh[3].Box(new Vector3(2+sx*1.05f,y+.4f,2+sz*.48f),new Vector3(.09f,.8f,.09f));
                box(7,new Vector3(w/2-1.6f,y+.43f,1.5f),new Vector3(1.5f,.7f,3),true);
                box(3,new Vector3(w/2-1.6f,y+.7f,3),new Vector3(1.5f,1.25f,.15f),false);
                box(0,new Vector3(w/2-1.6f,y+.85f,2.4f),new Vector3(1.15f,.18f,.5f),false);
                box(3,new Vector3(-2,y+1.2f,d/2-.6f),new Vector3(2.2f,2.4f,.7f),true);
                for(int j=0;j<4;j++)mesh[2].Box(new Vector3(-2,y+.3f+j*.57f,d/2-1),new Vector3(2.25f,.055f,.06f));
                loot.Add(new Vector3(2,y+.86f,2));loot.Add(new Vector3(0,y+(floor==0?.2f:.09f),-2));
            }
            // Gabled roof with individually modelled curved ridge tiles, gutters and chimneys.
            float rise=biome==1||biome==3?0:biome==2?4.2f:warehouse?1.7f:2.7f;float roofRun=d/2+(biome==2?1.6f:.65f);float angle=Mathf.Atan2(rise,roofRun)*Mathf.Rad2Deg;
            if(biome!=1&&biome!=3) for(int side=-1;side<=1;side+=2){Quaternion rot=Quaternion.Euler(side*angle,0,0);
                mesh[4].Box(new Vector3(0,h+rise/2,side*roofRun/2),new Vector3(w+1.3f,.22f,Mathf.Sqrt(roofRun*roofRun+rise*rise)),rot);
                for(float xx=-w/2-.5f;xx<w/2+.6f;xx+=.42f)for(int row=0;row<12;row++){
                    float z=(row+.5f)*roofRun/12;Vector3 a=new Vector3(xx,h+rise*(1-z/roofRun)+.13f,side*z);
                    mesh[4].Beam(a-rot*Vector3.forward*.27f,a+rot*Vector3.forward*.27f,.055f,5);}
                mesh[5].Beam(new Vector3(-w/2-.6f,h-.06f,side*roofRun),new Vector3(w/2+.6f,h-.06f,side*roofRun),.11f,10);
                for(int corner=-1;corner<=1;corner+=2)mesh[5].Beam(new Vector3(corner*(w/2+.3f),.3f,side*(d/2+.3f)),new Vector3(corner*(w/2+.3f),h,side*(d/2+.3f)),.065f,8);
            }
            for(int side=-1;side<=1;side+=2){Vector3 a=new Vector3(side*w/2,h,-d/2),b=new Vector3(side*w/2,h+rise,0),c=new Vector3(side*w/2,h,d/2);if(rise>0){if(side>0)mesh[0].Triangle(a,b,c);else mesh[0].Triangle(c,b,a);}}
            if(biome==0){
            box(1,new Vector3(w/4,h+2.7f,1.7f),new Vector3(.85f,3,.9f),false);
            box(2,new Vector3(w/4,h+4.25f,1.7f),new Vector3(1.05f,.16f,1.1f),false);
            mesh[5].Beam(new Vector3(-2,h+rise,0),new Vector3(-2,h+rise+2.8f,0),.025f,8);
            for(int j=0;j<5;j++)mesh[5].Beam(new Vector3(-2.8f,h+rise+1.2f+j*.3f,0),new Vector3(-1.2f,h+rise+1.2f+j*.3f,0),.017f,6);
            }else if(biome==3){
                box(4,new Vector3(0,h+.15f,0),new Vector3(w+.5f,.3f,d+.5f),true);
                box(5,new Vector3(w*.25f,h+.8f,d*.2f),new Vector3(2.4f,1.3f,2.4f),false);
                // Continuous shop canopy and metal facade fins; no added roof trap.
                mesh[5].Box(new Vector3(0,2.8f,-d/2-.65f),new Vector3(w+.24f,.12f,1.3f));
                for(int side=-1;side<=1;side+=2)for(int end=-1;end<=1;end+=2)mesh[5].Box(new Vector3(side*(w/2+.1f),h*.5f,end*(d/2+.05f)),new Vector3(.16f,h,.18f));
            }else if(biome==1){
                box(4,new Vector3(0,h+.1f,0),new Vector3(w+.5f,.3f,d+.5f),true);
                for(int side=-1;side<=1;side+=2){box(0,new Vector3(side*w/2,h+.65f,0),new Vector3(.3f,1.1f,d),true);box(0,new Vector3(side*(w/4+.5f),h+.65f,-d/2),new Vector3(w/2-1,1.1f,.3f),true);}
                // A two-metre terrace exit prevents roof landings from trapping bots behind the parapet.
                box(0,new Vector3(0,h+.65f,d/2),new Vector3(w,1.1f,.3f),true);
                box(2,new Vector3(w*.25f,h+.8f,d*.2f),new Vector3(2.4f,1.3f,2.4f),false);
                mesh[3].Box(new Vector3(0,2.8f,-d/2-1.5f),new Vector3(w*.75f,.12f,3));
                for(int side=-1;side<=1;side+=2)mesh[3].Beam(new Vector3(side*w*.34f,.2f,-d/2-2.8f),new Vector3(side*w*.34f,2.8f,-d/2-2.8f),.09f,8);
            }else{
                // Timber corner frames and deep monsoon eaves preserve all door/window openings.
                for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)mesh[3].Beam(new Vector3(x*(w/2+.15f),0,z*(d/2+.15f)),new Vector3(x*(w/2+.15f),h+.2f,z*(d/2+.15f)),.17f,8);
                for(int f=0;f<floors;f++)mesh[3].Box(new Vector3(0,f*3.25f+2.85f,-d/2-.3f),new Vector3(w+.8f,.18f,.4f));
            }
            // Roof collider matches slopes; occupants cannot shoot through roofs.
            box(7,new Vector3(0,h,0),new Vector3(w,.2f,d),true);
            // Front stoop and a porch light fixture.
            box(2,new Vector3(w/(Mathf.RoundToInt(w/3.4f))* .5f,.11f,-d/2-1),new Vector3(2.7f,.22f,2),true);
            box(5,new Vector3(2.3f,2.7f,-d/2-.35f),new Vector3(.3f,.4f,.3f),false);
            var result=new BuildingModel{near=new Mesh[8],medium=new Mesh[8],far=new Mesh[8],collision=cols.ToArray(),loot=loot.ToArray(),windows=windows.ToArray(),height=h+rise+3};
            for(int i=0;i<8;i++){result.near[i]=mesh[i].Finish("Detailed architecture "+variant+" surface "+i);result.triangles+=result.near[i].triangles.Length/3;}
            // Distant geometry keeps wall thickness and actual openings, so approaching a house
            // never replaces sealed window cards with open rooms. Use the biome's actual roof.
            var roof=new MeshDraft();
            if(biome==1||biome==3)roof.Box(new Vector3(0,h+(biome==3?.15f:.1f),0),new Vector3(w+.5f,.3f,d+.5f));
            else for(int side=-1;side<=1;side+=2)roof.Box(new Vector3(0,h+rise/2,side*roofRun/2),new Vector3(w+1.3f,.22f,Mathf.Sqrt(roofRun*roofRun+rise*rise)),Quaternion.Euler(side*angle,0,0));
            for(int side=-1;side<=1;side+=2){Vector3 a=new Vector3(side*w/2,h,-d/2),b=new Vector3(side*w/2,h+rise,0),c=new Vector3(side*w/2,h,d/2);if(rise>0){if(side>0)distant[0].Triangle(a,b,c);else distant[0].Triangle(c,b,a);}}
            if(biome==1){for(int side=-1;side<=1;side+=2){distant[0].Box(new Vector3(side*w/2,h+.65f,0),new Vector3(.3f,1.1f,d));distant[0].Box(new Vector3(side*(w/4+.5f),h+.65f,-d/2),new Vector3(w/2-1,1.1f,.3f));}distant[0].Box(new Vector3(0,h+.65f,d/2),new Vector3(w,1.1f,.3f));
                distant[3].Box(new Vector3(0,2.8f,-d/2-1.5f),new Vector3(w*.75f,.12f,3));}
            if(biome==3){distant[5].Box(new Vector3(0,2.8f,-d/2-.65f),new Vector3(w+.24f,.12f,1.3f));distant[5].Box(new Vector3(w*.25f,h+.8f,d*.2f),new Vector3(2.4f,1.3f,2.4f));}
            if(biome==0){distant[1].Box(new Vector3(w/4,h+2.7f,1.7f),new Vector3(.85f,3,.9f));distant[2].Box(new Vector3(w/4,h+4.25f,1.7f),new Vector3(1.05f,.16f,1.1f));}
            distant[7].Box(new Vector3(0,h,0),new Vector3(w,.2f,d));
            for(int i=0;i<8;i++)result.far[i]=i==4?roof.Finish("Distant biome roof"):distant[i].Finish("Distant open facade surface "+i);
            // Midrange keeps the walls/openings and furniture; heavy tiles/shutters disappear with the near LOD.
            for(int i=0;i<8;i++)result.medium[i]=i==4?result.far[4]:i==5?result.far[5]:result.near[i];
            return result;
        }
    }
}
