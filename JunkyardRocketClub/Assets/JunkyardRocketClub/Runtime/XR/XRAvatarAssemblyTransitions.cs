using System.Collections.Generic;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed partial class XRAvatarAssembly
    {
        public bool AnimateChanges=true;
        public static bool ReduceMotion;
        sealed class PartFade{public Renderer renderer;public Mesh mesh;public float at,delay,duration;public bool outgoing;}
        readonly List<PartFade> partFades=new();MaterialPropertyBlock partBlock;
        XRAvatarParts.Part paletteFrom,paletteTo;float paletteAt=-1;
        public int TransitionCount=>partFades.Count;
        bool Animated=>Application.isPlaying&&AnimateChanges&&!ReduceMotion&&gameObject.activeInHierarchy;
        void Visibility(Renderer renderer,float value)
        {if(!renderer)return;partBlock??=new MaterialPropertyBlock();renderer.GetPropertyBlock(partBlock);partBlock.SetFloat("_PartVisibility",value);renderer.SetPropertyBlock(partBlock);}
        void BeginOldPart(SkinnedMeshRenderer source)
        {
            if(!Animated||!source.enabled||!source.sharedMesh||source.forceRenderingOff)return;
            var mesh=new Mesh{name="Temporary avatar replacement"};source.BakeMesh(mesh);
            var go=new GameObject("Avatar part · outgoing");go.layer=source.gameObject.layer;go.transform.SetParent(source.transform.parent,false);go.transform.SetLocalPositionAndRotation(source.transform.localPosition,source.transform.localRotation);go.transform.localScale=source.transform.localScale;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterials=source.sharedMaterials;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            partBlock??=new MaterialPropertyBlock();source.GetPropertyBlock(partBlock);partBlock.SetFloat("_SpawnProgress",1);partBlock.SetFloat("_PartVisibility",1);renderer.SetPropertyBlock(partBlock);
            partFades.Add(new PartFade{renderer=renderer,mesh=mesh,at=Time.unscaledTime,duration=.1f,outgoing=true});
        }
        void BeginNewPart(Renderer renderer)
        {if(!Animated){Visibility(renderer,1);return;}Visibility(renderer,0);partFades.Add(new PartFade{renderer=renderer,at=Time.unscaledTime,delay=.1f,duration=.16f});}
        void BeginPaletteTransition(string from,string to)
        {if(!Animated)return;paletteFrom=XRAvatarParts.Active.Find(XRAvatarParts.Kind.Palette,from);paletteTo=XRAvatarParts.Active.Find(XRAvatarParts.Kind.Palette,to);paletteAt=Time.unscaledTime;}
        void CompletePartTransitions()
        {
            foreach(var fade in partFades)if(fade.outgoing){if(fade.renderer){fade.renderer.gameObject.SetActive(false);if(Application.isPlaying)Destroy(fade.renderer.gameObject);else DestroyImmediate(fade.renderer.gameObject);}if(fade.mesh){if(Application.isPlaying)Destroy(fade.mesh);else DestroyImmediate(fade.mesh);}}else Visibility(fade.renderer,1);
            partFades.Clear();paletteAt=-1;
        }
        void Update()
        {
            for(int i=partFades.Count-1;i>=0;i--){var fade=partFades[i];float t=ReduceMotion?1:Mathf.Clamp01((Time.unscaledTime-fade.at-fade.delay)/fade.duration);Visibility(fade.renderer,fade.outgoing?1-t:t);if(t<1)continue;if(fade.outgoing){if(fade.renderer)Destroy(fade.renderer.gameObject);if(fade.mesh)Destroy(fade.mesh);}partFades.RemoveAt(i);}
            if(paletteAt<0||paletteFrom==null||paletteTo==null)return;float p=Mathf.Clamp01((Time.unscaledTime-paletteAt)/.16f);
            partBlock??=new MaterialPropertyBlock();foreach(var pair in materials){pair.Key.GetPropertyBlock(partBlock);partBlock.SetColor("_ClothingColor",Color.Lerp(paletteFrom.colour,paletteTo.colour,p));partBlock.SetFloat("_StyleMix",Mathf.Lerp(paletteFrom.tint,paletteTo.tint,p));pair.Key.SetPropertyBlock(partBlock);}if(p>=1)paletteAt=-1;
        }
        void OnDisable(){CompletePartTransitions();}
        void OnDestroy(){CompletePartTransitions();}
    }
}
