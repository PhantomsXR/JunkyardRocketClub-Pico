using System.Collections.Generic;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed partial class XRTabletopWeather
    {
        sealed class Surface
        {public Renderer renderer;public int slot;public Color color;public float smoothness;public bool roof;public MaterialPropertyBlock original=new MaterialPropertyBlock(),working=new MaterialPropertyBlock();}
        readonly List<Surface> surfaces=new List<Surface>();
        readonly List<MeshRenderer> snowCaps=new List<MeshRenderer>();Material snowMaterial;float priorWet=-1,priorSnow=-1;
        void CaptureWeatherSurfaces()
        {
            // Only opaque authored miniature props. Never touch UI, avatars, rockets or vendor materials.
            foreach(var renderer in table.Diorama.Root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials=renderer.sharedMaterials;
                if(renderer.name=="Park · Teal")CaptureRoofSnow(renderer);
                for(int i=0;i<materials.Length;i++)
                {
                    var m=materials[i];if(!m||m.shader.name!="Universal Render Pipeline/Lit"||!m.HasProperty("_BaseColor")||m.renderQueue>=3000)continue;
                    var entry=new Surface{renderer=renderer,slot=i,color=m.GetColor("_BaseColor"),smoothness=m.GetFloat("_Smoothness"),roof=m.name.ToLowerInvariant().Contains("roof")||renderer.name.ToLowerInvariant().Contains("roof")};
                    renderer.GetPropertyBlock(entry.original,i);surfaces.Add(entry);
                }
            }
        }
        void UpdateWeatherSurfaces()
        {
            foreach(var cap in snowCaps)if(cap)cap.enabled=Snow>.005f;
            if(Mathf.Abs(priorWet-Wet)<.002f&&Mathf.Abs(priorSnow-Snow)<.002f)return;priorWet=Wet;priorSnow=Snow;
            foreach(var entry in surfaces)if(entry.renderer)
            {
                entry.renderer.GetPropertyBlock(entry.working,entry.slot);
                entry.working.SetFloat("_Smoothness",Mathf.Lerp(entry.smoothness,Mathf.Min(.65f,entry.smoothness+.18f),Wet));
                entry.working.SetColor("_BaseColor",entry.roof?Color.Lerp(entry.color,new Color(.88f,.94f,.91f,entry.color.a),Snow*.95f):entry.color);
                entry.renderer.SetPropertyBlock(entry.working,entry.slot);
            }
        }
        void CaptureRoofSnow(MeshRenderer renderer)
        {
            var mesh=Resources.Load<Mesh>("XRLaunchPark/Meshes/RoofSnow");if(!mesh)return;
            if(!snowMaterial)snowMaterial=new Material(Shader.Find("JRC/XR/Snow Cap"));
            var go=new GameObject("Weather · roof snow only");go.layer=2;go.transform.SetParent(renderer.transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var cap=go.AddComponent<MeshRenderer>();cap.sharedMaterial=snowMaterial;cap.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;cap.enabled=false;snowCaps.Add(cap);
        }
        void DisposeWeatherSurfaces(){foreach(var cap in snowCaps)if(cap)Destroy(cap.gameObject);if(snowMaterial)Destroy(snowMaterial);}
        void RestoreWeatherSurfaces(){foreach(var entry in surfaces)if(entry.renderer)entry.renderer.SetPropertyBlock(entry.original,entry.slot);priorWet=priorSnow=-1;}
    }
}
