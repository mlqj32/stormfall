using System;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace Stormfall
{
    [Serializable] public class VisualSurface {public string id;public Material material;public Texture2D color,normal,mask;public float meters;}
    [Serializable] public class VisualMeshPart {public Mesh mesh;public Material material;}
    [Serializable] public class VisualLod {public VisualMeshPart[] parts;}
    [Serializable] public class VisualModel {public string id;public float height;public VisualLod[] lods;public VisualMeshPart impostor;}
    public sealed class VisualLibrary : ScriptableObject
    {
        public VisualSurface[] surfaces;public VisualModel[] models;public Texture sky;public Cubemap reflection;
        public PostProcessResources postProcessing;
        static VisualLibrary cached;
        public static VisualLibrary I=>cached?cached:(cached=Resources.Load<VisualLibrary>("VisualOverhaul/Library"));
        public VisualSurface Surface(string id)=>Array.Find(surfaces,s=>s.id==id);
        public VisualModel Model(string id)=>Array.Find(models,m=>m.id==id);
        public Material Material(string id,Color tint)
        {var source=Surface(id);if(source==null)throw new InvalidOperationException("Missing PBR surface "+id);var m=new Material(source.material);m.SetColor("_Color",tint);return m;}
        public void ApplyGround(Material ground,int variant)
        {
            string primary=variant==3?"worn_plaster_wall":variant==1?"coast_sand_01":"leafy_grass";
            string secondary=variant==3?"leafy_grass":variant==1?"dry_ground_rocks":"forest_floor";
            string[] ids={primary,secondary,"rock_face_03","coast_sand_01"};
            for(int i=0;i<ids.Length;i++){var s=Surface(ids[i]);ground.SetTexture("_Color"+i,s.color);ground.SetTexture("_Normal"+i,s.normal);ground.SetTexture("_Mask"+i,s.mask);ground.SetFloat("_Scale"+i,1/s.meters);}
            ground.SetFloat("_MapVariant",variant);
        }
    }
}
