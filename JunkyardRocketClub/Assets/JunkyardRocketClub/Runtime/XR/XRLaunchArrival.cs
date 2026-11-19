using System;
using System.Collections.Generic;
using UnityEngine;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub
{
    // The buffered replay model is not a live assembly transfer. Reveal it on
    // the existing shared countdown, using the same tabletop teleport shader.
    public sealed class XRLaunchArrival:IDisposable
    {
        const float CountdownSeconds=3,RevealSeconds=.36f;
        readonly Dictionary<Renderer,Material[]> originals=new();
        readonly Dictionary<Renderer,bool> hidden=new();
        readonly Dictionary<Renderer,float> density=new();
        readonly Dictionary<Material,Material> holograms=new();
        readonly MaterialPropertyBlock block=new();
        readonly XRTabletopWorkshop table;readonly string source;
        bool started,finished;
        public bool Pending=>!started&&!finished;
        public bool Active=>started&&!finished;
        public float Dissolve {get;private set;}=1;
        public XRLaunchArrival(XRTabletopWorkshop owner,Transform rocket,string id)
        {
            table=owner;source=id;
            foreach(var renderer in rocket.GetComponentsInChildren<Renderer>(true))
            {
                originals[renderer]=renderer.sharedMaterials;hidden[renderer]=renderer.forceRenderingOff;renderer.forceRenderingOff=true;
                var mesh=renderer.GetComponent<MeshFilter>()?.sharedMesh??(renderer as SkinnedMeshRenderer)?.sharedMesh;
                var size=mesh?mesh.bounds.size:Vector3.zero;float span=Mathf.Max(size.x,Mathf.Max(size.y,size.z));
                density[renderer]=span>.00001f?72/span:145;
            }
        }
        public void Render(HeightMatchSnapshot state,double now,bool review,Vector3 point)
        {
            if(finished)return;
            if(!review&&state?.phase==HeightMatchPhase.Buffering)return;
            // The authority already runs a three-second countdown. Delayed peers
            // join its current progress; reconnects/reviews never replay arrival.
            float elapsed=state==null?RevealSeconds:(float)(now-(state.deadline-CountdownSeconds));
            if(review||state?.phase!=HeightMatchPhase.Countdown||elapsed>=RevealSeconds){Dispose();return;}
            if(!started)
            {
                started=true;var shader=Shader.Find("JRC/XR/Teleport Dissolve");
                if(!shader){Dispose();return;}
                foreach(var pair in originals)
                {
                    if(!pair.Key)continue;var materials=new Material[pair.Value.Length];
                    for(int i=0;i<materials.Length;i++)
                    {
                        var original=pair.Value[i];if(!original){materials[i]=original;continue;}
                        if(!holograms.TryGetValue(original,out var material))
                        {
                            material=new Material(shader);var tint=original.HasProperty("_BaseColor")?original.GetColor("_BaseColor"):Color.white;
                            material.SetColor("_Tint",Color.Lerp(tint,new Color(.6f,.9f,1),.55f));holograms[original]=material;
                        }
                        materials[i]=material;
                    }
                    pair.Key.sharedMaterials=materials;pair.Key.forceRenderingOff=hidden[pair.Key];
                }
                table.Effects.Emit("TELEPORT",point,source:source);
            }
            Dissolve=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/RevealSeconds));
            foreach(var renderer in originals.Keys)if(renderer)Paint(renderer,Dissolve);
        }
        void Paint(Renderer renderer,float value,bool restore=false)
        {
            renderer.GetPropertyBlock(block);block.SetFloat("_Dissolve",value);block.SetFloat("_DissolveDensity",restore?145:density[renderer]);renderer.SetPropertyBlock(block);
            // An existing per-material block takes precedence over the renderer
            // block. Keep its tint/finish while giving every submesh the reveal.
            for(int i=0;i<originals[renderer].Length;i++)
            {renderer.GetPropertyBlock(block,i);if(block.isEmpty)continue;block.SetFloat("_Dissolve",value);block.SetFloat("_DissolveDensity",restore?145:density[renderer]);renderer.SetPropertyBlock(block,i);}
        }
        public void Dispose()
        {
            if(finished)return;finished=true;Dissolve=0;
            foreach(var pair in originals)if(pair.Key)
            {pair.Key.sharedMaterials=pair.Value;pair.Key.forceRenderingOff=hidden[pair.Key];Paint(pair.Key,0,true);}
            foreach(var material in holograms.Values)if(material)UnityEngine.Object.Destroy(material);
            originals.Clear();hidden.Clear();density.Clear();holograms.Clear();
        }
    }
}
