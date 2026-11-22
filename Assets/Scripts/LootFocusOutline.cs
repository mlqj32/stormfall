using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    // One silhouette mask for the selected item, composited after temporal AA.
    [RequireComponent(typeof(Camera))]
    public sealed class LootFocusOutline : MonoBehaviour
    {
        Material material;CommandBuffer commands;Camera view;
        public LootPickup Highlighted {get;private set;}
        public int DrawnRenderers {get;private set;}
        void Awake(){view=GetComponent<Camera>();}
        public void Composite(RenderTexture source,RenderTexture destination)
        {
            var g=StormGame.I;var player=g?g.player:null;
            Highlighted=player&&player.CanFocusLoot?player.nearby:null;DrawnRenderers=0;
            if(!Highlighted||Highlighted.taken||!Highlighted.available||!Highlighted.gameObject.activeInHierarchy){Highlighted=null;Graphics.Blit(source,destination);return;}
            if(!material)material=new Material(Shader.Find("Hidden/Stormfall/LootFocusOutline"));
            if(commands==null)commands=new CommandBuffer{name="Focused pickup silhouette"};
            var mask=RenderTexture.GetTemporary(source.width,source.height,0,RenderTextureFormat.R8,RenderTextureReadWrite.Linear);
            mask.filterMode=FilterMode.Point;
            commands.Clear();commands.SetRenderTarget(mask);commands.ClearRenderTarget(false,true,Color.clear);
            // CommandBuffer converts camera projection to GPU convention itself.
            // Pre-converting it would flip Y twice and corrupt scene-depth comparisons.
            commands.SetViewProjectionMatrices(view.worldToCameraMatrix,view.nonJitteredProjectionMatrix);
            foreach(var renderer in Highlighted.FocusRenderers)
            {
                if(!renderer||!renderer.enabled||!renderer.gameObject.activeInHierarchy)continue;
                var filter=renderer.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;
                for(int s=0;s<filter.sharedMesh.subMeshCount;s++)commands.DrawRenderer(renderer,material,s,0);
                DrawnRenderers++;
            }
            Graphics.ExecuteCommandBuffer(commands);
            material.SetTexture("_FocusMask",mask);
            material.SetColor("_OutlineColor",Highlighted.CanAccept(player)?new Color(1,.77f,.19f):StormUITheme.Red);
            Graphics.Blit(source,destination,material,1);
            RenderTexture.ReleaseTemporary(mask);
        }
        void OnDisable(){Highlighted=null;DrawnRenderers=0;}
        void OnDestroy(){commands?.Release();if(material)Destroy(material);}
    }
}
