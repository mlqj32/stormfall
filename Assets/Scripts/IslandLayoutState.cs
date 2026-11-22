using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    public static partial class IslandLayout
    {
        // Each map owns its layout, including in-progress work. The menu restores the
        // displayed map between build slices, so its camera and grass never sample
        // another map's terrain. Completed layouts are reused without recomputation.
        public sealed class Snapshot
        {
            internal int variant,links,bins;internal float kilometres;
            internal bool ready,preparing;internal float[] heights,distances,altitudes;
            internal Vector2[] centers;internal Vector3[] deployments,landmarks;
            internal List<Road> roads;internal List<Plot> plots;internal List<Vector3> parking;internal Road[] streets;
        }
        static readonly Dictionary<int,Snapshot> layoutCache=new Dictionary<int,Snapshot>();
        public static Snapshot Capture()=>new Snapshot{variant=MapVariant,links=RoadLinks,bins=VariedHeadingBins,kilometres=RoadKilometres,
            ready=ready,preparing=preparing,heights=heights,distances=roadDistances,altitudes=routeAltitudes,centers=Centers,
            deployments=Deployments,landmarks=Landmarks,roads=Roads,plots=Plots,parking=Parking,streets=Streets};
        public static void Restore(Snapshot s)
        {
            MapVariant=s.variant;RoadLinks=s.links;VariedHeadingBins=s.bins;RoadKilometres=s.kilometres;ready=s.ready;preparing=s.preparing;
            heights=s.heights;roadDistances=s.distances;routeAltitudes=s.altitudes;Centers=s.centers;Deployments=s.deployments;
            Landmarks=s.landmarks;Roads=s.roads;Plots=s.plots;Parking=s.parking;Streets=s.streets;
        }
    }
    public partial class IslandWorld
    {
        readonly HashSet<Mesh> ownedMeshes=new HashSet<Mesh>();
        readonly HashSet<Material> ownedMaterials=new HashSet<Material>();
        internal Material menuSky;internal Light menuSun;
        readonly List<Collider> menuColliders=new List<Collider>();
        bool menuPhysicsDisabled;
        public IEnumerable<int> PrepareMenuPhysics()
        {
            if(menuPhysicsDisabled)yield break;
            menuColliders.Clear();int index=0;
            foreach(var collider in GetComponentsInChildren<Collider>(true))
            {
                if(collider.enabled){menuColliders.Add(collider);collider.enabled=false;}
                if(++index%64==0)yield return 0;
            }
            menuPhysicsDisabled=true;
        }
        public void SetMenuPhysics(bool menu)
        {
            if(menu){foreach(var step in PrepareMenuPhysics()){}return;}
            if(!menuPhysicsDisabled)return;
            foreach(var collider in menuColliders)if(collider)collider.enabled=true;
            menuColliders.Clear();menuPhysicsDisabled=false;
        }
        void OnDestroy()
        {
            foreach(var mesh in ownedMeshes)if(mesh)Destroy(mesh);
            foreach(var material in ownedMaterials)if(material)Destroy(material);
            if(menuSky)Destroy(menuSky);
        }
    }
}
