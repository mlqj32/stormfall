using UnityEngine;

namespace Stormfall
{
    public sealed class AirdropSmoke : MonoBehaviour
    {
        public static readonly System.Collections.Generic.List<AirdropSmoke> Active=new System.Collections.Generic.List<AirdropSmoke>();
        void OnEnable(){Active.Add(this);}void OnDisable(){Active.Remove(this);}
        public const float Duration=150;
        public ParticleSystem Plume {get;private set;}
        float age;
        public bool Emitting=>isActiveAndEnabled&&age<Duration;
        void Awake()
        {
            Plume=new GameObject("Persistent red airdrop smoke").AddComponent<ParticleSystem>();Plume.transform.SetParent(transform,false);Plume.transform.localPosition=Vector3.up;
            Plume.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=Plume.main;main.loop=true;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;main.startLifetime=new ParticleSystem.MinMaxCurve(9,14);main.startSpeed=new ParticleSystem.MinMaxCurve(3,5);main.startSize=new ParticleSystem.MinMaxCurve(3,5);main.startColor=new Color(.8f,.025f,.015f,.8f);main.maxParticles=600;
            var emission=Plume.emission;emission.rateOverTime=28;
            var shape=Plume.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=9;shape.radius=.55f;shape.rotation=new Vector3(-90,0,0);
            var velocity=Plume.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;velocity.x=.5f;velocity.y=1.3f;velocity.z=.2f;
            var size=Plume.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.45f,1,2.8f));
            var color=Plume.colorOverLifetime;color.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(.7f,.5f,.5f),1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.85f,.08f),new GradientAlphaKey(.45f,.65f),new GradientAlphaKey(0,1)});color.color=gradient;
            var renderer=Plume.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=StormFX.I.smokeMaterial;renderer.sortMode=ParticleSystemSortMode.Distance;renderer.maxParticleSize=.3f;
            Plume.Play();
        }
        void Update()
        {
            var g=StormGame.I;if(!g.InMatch){Plume.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);return;}
            if(g.paused){if(Plume.isPlaying)Plume.Pause();return;}
            age+=Time.deltaTime;if(age>=Duration){Plume.Stop(true,ParticleSystemStopBehavior.StopEmitting);return;}if(Plume.isPaused)Plume.Play();
        }
    }
}
