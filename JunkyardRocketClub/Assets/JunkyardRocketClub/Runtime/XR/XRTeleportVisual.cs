using System.Collections.Generic;
using UnityEngine;

namespace JunkyardRocketClub
{
    [DefaultExecutionOrder(400)]
    public sealed class XRTeleportVisual:MonoBehaviour
    {
        XRTabletopWorkshop table;readonly Dictionary<Renderer,Material[]> original=new Dictionary<Renderer,Material[]>();readonly Dictionary<Material,Material> holograms=new Dictionary<Material,Material>();MaterialPropertyBlock block;bool running,arrived;
        public void Setup(XRTabletopWorkshop owner){table=owner;block=new MaterialPropertyBlock();}
        void LateUpdate()
        {
            var s=table.Session;bool active=s.IsTransferring&&(s.phase==SessionPhase.Mounted||s.phase==SessionPhase.Build);
            if(!active){if(running)Restore();return;}
            if(!running)
            {
                running=true;arrived=false;table.Effects.Emit("TELEPORT",(s.TransferToLaunch?table.Layout.assemblyAnchor.position:table.LaunchDisplayPoint)+table.Layout.playSpaceAnchor.up*.06f);
                foreach(var r in GetComponentsInChildren<Renderer>(true))
                {
                    original[r]=r.sharedMaterials;var mats=new Material[r.sharedMaterials.Length];
                    for(int i=0;i<mats.Length;i++){var source=r.sharedMaterials[i];if(!holograms.TryGetValue(source,out var material)){material=new Material(Shader.Find("JRC/XR/Teleport Dissolve"));var tint=source.HasProperty("_BaseColor")?source.GetColor("_BaseColor"):Color.white;material.SetColor("_Tint",Color.Lerp(tint,new Color(.6f,.9f,1),.55f));holograms[source]=material;}mats[i]=material;}r.sharedMaterials=mats;
                }
            }
            float t=s.TransferProgress;if(!arrived&&t>=.5f){arrived=true;table.Effects.Emit("TELEPORT",(s.TransferToLaunch?table.LaunchDisplayPoint:table.Layout.assemblyAnchor.position)+table.Layout.playSpaceAnchor.up*.06f);}
            float dissolve=t<.5f?Mathf.Clamp01(t/.44f):Mathf.Clamp01((1-t)/.44f);
            foreach(var pair in original)if(pair.Key){pair.Key.GetPropertyBlock(block);block.SetFloat("_Dissolve",dissolve);pair.Key.SetPropertyBlock(block);}
        }
        void Restore(){foreach(var pair in original)if(pair.Key){pair.Key.sharedMaterials=pair.Value;pair.Key.GetPropertyBlock(block);block.SetFloat("_Dissolve",0);pair.Key.SetPropertyBlock(block);}original.Clear();running=false;}
        void OnDisable(){if(running)Restore();}
        void OnDestroy(){Restore();foreach(var m in holograms.Values)if(m)Destroy(m);}
    }
}
