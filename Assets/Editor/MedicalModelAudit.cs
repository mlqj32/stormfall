using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Stormfall;

public static class MedicalModelAudit
{
    public static void Run()
    {
        try
        {
            Directory.CreateDirectory("Validation/MedicalModels");
            var after=new List<string>{"map,seed,baseline_medkits,extra_indoor,extra_outdoor,total_medkits,ground_medkits,districts,min_district_medkits"};
            var rows=new List<string>{"map,seed,anchors,medkits,ground_floor_medkits,outdoor_medkits,districts_with_medkits,min_district_medkits"};
            for(int map=0;map<4;map++)
            {
                IslandLayout.SelectVariant(map);var go=new GameObject("Audit world");var world=go.AddComponent<IslandWorld>();world.Generate();
                LootDistribution.EnsureDistrictSupplies(world);RuralSupplies.Ensure(world);
                for(int seed=1;seed<=32;seed++)
                {
                    var plan=LootDistribution.Build(world.lootAnchors,seed);int all=0,ground=0,outdoor=0;var districts=new int[25];
                    for(int i=0;i<plan.Length;i++)if(plan[i]==LootKind.Medkit){all++;if(world.lootAnchors[i].groundFloor)ground++;if(world.lootAnchors[i].outdoor)outdoor++;districts[LootDistribution.District(world.lootAnchors[i])]++;}
                    rows.Add(map+","+seed+","+plan.Length+","+all+","+ground+","+outdoor+","+districts.Count(n=>n>0)+","+districts.Min());
                    if(all==0||ground==0||outdoor==0)throw new Exception("Medical supplies absent map="+map+" seed="+seed);
                    var extra=LootDistribution.AdditionalMedical(world.lootAnchors,seed);var repeat=LootDistribution.AdditionalMedical(world.lootAnchors,seed);
                    int inside=0,outside=0;var groundDistricts=new int[25];var unique=new HashSet<Vector3>();
                    for(int n=0;n<extra.Count;n++)
                    {
                        var a=extra[n];if(!a.groundFloor||!unique.Add(a.entry)||a.position!=repeat[n].position)throw new Exception("Invalid medical reservation");
                        if(a.outdoor)outside++;else inside++;groundDistricts[LootDistribution.District(a)]++;districts[LootDistribution.District(a)]++;
                    }
                    if(inside==0||outside==0||groundDistricts.Min()<1)throw new Exception("Ground medical district missing");
                    after.Add(map+","+seed+","+all+","+inside+","+outside+","+(all+extra.Count)+","+(ground+extra.Count)+","+districts.Count(n=>n>0)+","+districts.Min());
                }
                Debug.Log("MEDICAL_AUDIT_MAP "+map+" anchors="+world.lootAnchors.Count);UnityEngine.Object.DestroyImmediate(go);
            }
            File.WriteAllLines("Validation/MedicalModels/medical-baseline.csv",rows);
            File.WriteAllLines("Validation/MedicalModels/medical-after.csv",after);
            var models=new List<string>{"slot,vertices,triangles,materials,largest_texture,humanoid,animation_clips"};
            for(int i=0;i<7;i++)
            {
                string path="Assets/Resources/Stormfall/Characters/AnimeFemale_"+(char)('A'+i)+".prefab";var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                int vertices=0,triangles=0,materials=0,largest=0;foreach(var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {vertices+=r.sharedMesh.vertexCount;triangles+=r.sharedMesh.triangles.Length/3;materials+=r.sharedMaterials.Length;foreach(var m in r.sharedMaterials)if(m)foreach(string prop in m.GetTexturePropertyNames()){var t=m.GetTexture(prop);if(t)largest=Math.Max(largest,Math.Max(t.width,t.height));}}
                var animator=root.GetComponentInChildren<Animator>(true);int clips=animator&&animator.runtimeAnimatorController?animator.runtimeAnimatorController.animationClips.Length:0;
                models.Add((char)('A'+i)+","+vertices+","+triangles+","+materials+","+largest+","+(animator&&animator.avatar&&animator.avatar.isHuman)+","+clips);
            }
            File.WriteAllLines("Validation/MedicalModels/model-baseline.csv",models);Debug.Log("MEDICAL_MODEL_AUDIT_PASS maps=4 seeds=128 models=7");EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
