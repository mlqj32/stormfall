using UnityEngine;

namespace Stormfall
{
    // Composite after the scene's temporal AA so reticles stay sharp and share the exact aim ray.
    [RequireComponent(typeof(Camera))]
    public sealed class ScopePresentation : MonoBehaviour
    {
        Material material;
        public static int Mode(PlayerAgent p)=>!p||!p.IsScoped?0:p.ScopeZoom>1?3:p.CurrentOptic==Optic.Holographic?2:1;
        void OnRenderImage(RenderTexture source,RenderTexture destination)
        {
            var game=StormGame.I;int mode=game?Mode(game.player):0;
            var outline=GetComponent<LootFocusOutline>();
            // Reuse the existing final blit, so unfocused gameplay pays no additional fullscreen pass.
            if(mode==0){if(outline)outline.Composite(source,destination);else Graphics.Blit(source,destination);return;}
            if(!material)material=new Material(Shader.Find("Hidden/Stormfall/OpticOverlay"));
            material.SetFloat("_Mode",mode);material.SetFloat("_Aspect",source.width/(float)source.height);
            material.SetFloat("_Pixel",1f/source.height);
            if(outline&&game.player.CanFocusLoot&&game.player.nearby)
            {
                var focused=RenderTexture.GetTemporary(source.descriptor);outline.Composite(source,focused);
                Graphics.Blit(focused,destination,material);RenderTexture.ReleaseTemporary(focused);
            }
            else Graphics.Blit(source,destination,material);
        }
        void OnDestroy(){if(material)Destroy(material);}
    }
}
