using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Stormfall;

public static class MedicalBalanceAudit
{
    public static void Run()
    {
        try
        {
            string folder="Validation/FocusMedicalDistance";Directory.CreateDirectory(folder);
            var rows=new List<string>{"map,seed,total_pickups,medkits,bandages,healing_percent,medkit_percent,bandage_percent,medkits_within_healing_percent,heal_hp_per_100_players,district_min_percent,district_max_percent,extra_medkits,extra_bandages"};
            var districts=new List<string>{"map,seed,district,total_pickups,medkits,bandages,healing_percent,medkits_within_healing_percent,indoor_extra,outdoor_extra"};int checks=0;
            for(int map=0;map<4;map++)
            {
                IslandLayout.SelectVariant(map);var go=new GameObject("Medical density audit");var world=go.AddComponent<IslandWorld>();world.Generate();LootDistribution.EnsureDistrictSupplies(world);RuralSupplies.Ensure(world);
                for(int seed=1;seed<=32;seed++)
                {
                    var plan=LootDistribution.Build(world.lootAnchors,seed);var optics=LootDistribution.AdditionalOptics(world.lootAnchors,seed);
                    var kits=LootDistribution.AdditionalMedical(world.lootAnchors,seed);var dressings=LootDistribution.AdditionalMedical(world.lootAnchors,seed,true);
                    int[] total=new int[25],med=new int[25],band=new int[25],inside=new int[25],outside=new int[25];
                    for(int i=0;i<plan.Length;i++){int d=LootDistribution.District(world.lootAnchors[i]);total[d]++;if(plan[i]==LootKind.Medkit)med[d]++;if(plan[i]==LootKind.Bandage)band[d]++;}
                    foreach(var optic in optics)total[LootDistribution.District(optic.anchor)]++;
                    var unique=new HashSet<Vector3>();foreach(var a in world.lootAnchors)unique.Add(a.position);foreach(var optic in optics)unique.Add(optic.anchor.position);
                    for(int type=0;type<2;type++)foreach(var a in type==0?kits:dressings)
                    {
                        if(!a.groundFloor||!unique.Add(a.position))throw new Exception("Medical slot overlaps existing loot map="+map+" seed="+seed);
                        int d=LootDistribution.District(a);total[d]++;if(type==0)med[d]++;else band[d]++;if(a.outdoor)outside[d]++;else inside[d]++;
                    }
                    int all=0,mc=0,bc=0;float min=100,max=0;
                    for(int d=0;d<25;d++)
                    {
                        all+=total[d];mc+=med[d];bc+=band[d];float percent=(med[d]+band[d])*100f/total[d],ratio=med[d]*100f/(med[d]+band[d]);min=Mathf.Min(min,percent);max=Mathf.Max(max,percent);
                        districts.Add(map+","+seed+","+d+","+total[d]+","+med[d]+","+band[d]+","+percent.ToString("F3")+","+ratio.ToString("F3")+","+inside[d]+","+outside[d]);
                        if(med[d]<1||band[d]<2||percent<9||percent>15||ratio<25||ratio>45)throw new Exception("District medical imbalance map="+map+" seed="+seed+" district="+d+" share="+percent+" ratio="+ratio);checks++;
                    }
                    float share=(mc+bc)*100f/all;if(share<11||share>14||bc<mc*1.7f||bc>mc*2.3f)throw new Exception("Map medical density outside target map="+map+" seed="+seed);checks++;
                    rows.Add(map+","+seed+","+all+","+mc+","+bc+","+share.ToString("F3")+","+(mc*100f/all).ToString("F3")+","+(bc*100f/all).ToString("F3")+","+(mc*100f/(mc+bc)).ToString("F3")+","+((mc*75+bc*25)/100f).ToString("F2")+","+min.ToString("F3")+","+max.ToString("F3")+","+kits.Count+","+dressings.Count);
                }
                Debug.Log("MEDICAL_BALANCE_MAP "+map+" seeds=32");UnityEngine.Object.DestroyImmediate(go);EditorUtility.UnloadUnusedAssetsImmediate();GC.Collect();
            }
            File.WriteAllLines(folder+"/medical-balance.csv",rows);File.WriteAllLines(folder+"/medical-districts.csv",districts);
            Debug.Log("MEDICAL_BALANCE_AUDIT_PASS maps=4 seeds=128 checks="+checks);EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
