#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        [Serializable]sealed class PresentationReflectionReport
        {public bool passed,buildRun;public int reflectedRenderers,resolution=128;public float assemblyVariance,parkVariance,betweenRms;public Vector3 assemblyPosition,parkPosition;public string reason;}
        static void BakePresentationReflections()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before baking reflections.");
            var boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();var layout=boot.xrAssemblyLayout;var profile=layout.lighting;
            if(!profile)throw new InvalidOperationException("Missing the authored Meadow lighting profile.");
            var output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRAudioVisualPolish"));Directory.CreateDirectory(output);
            CaptureLightingReview(layout,"av-before");profile.Apply(layout);var probes=AuthoredLightingProbes(layout,profile);
            bool preview=layout.editPreview&&layout.editPreview.activeSelf,rig=boot.tabletopRigInstance&&boot.tabletopRigInstance.gameObject.activeSelf;
            var flags=new Dictionary<GameObject,StaticEditorFlags>();var cards=new GameObject("Temporary reflection cards · never saved");var materials=new List<Material>();
            var report=new PresentationReflectionReport{assemblyPosition=probes.assembly.transform.position,parkPosition=probes.park.transform.position,reason="The previous baked capture omitted movable tabletop renderers. Include ReflectionProbeStatic only for the offline bake, then restore every original flag."};
            void Include(GameObject go){if(flags.ContainsKey(go))return;var original=GameObjectUtility.GetStaticEditorFlags(go);flags.Add(go,original);GameObjectUtility.SetStaticEditorFlags(go,original|StaticEditorFlags.ReflectionProbeStatic);}
            void Card(Vector3 offset,Vector2 size,Color color)
            {
                var go=GameObject.CreatePrimitive(PrimitiveType.Quad);go.name="Offline softbox";go.layer=30;go.transform.SetParent(cards.transform,false);go.transform.position=probes.assembly.transform.position+offset;go.transform.rotation=Quaternion.LookRotation(offset.normalized);go.transform.localScale=new Vector3(size.x,size.y,1);
                var material=new Material(Shader.Find("Universal Render Pipeline/Unlit"));material.SetColor("_BaseColor",color);materials.Add(material);go.GetComponent<Renderer>().sharedMaterial=material;UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());Include(go);
            }
            Cubemap Bake(ReflectionProbe probe,string name)
            {
                string destination=LightingFolder+"/"+name+".exr";probe.mode=UnityEngine.Rendering.ReflectionProbeMode.Baked;probe.hdr=true;probe.resolution=128;probe.nearClipPlane=.015f;probe.farClipPlane=8;probe.cullingMask=~((1<<5)|(1<<6)|(1<<31));probe.clearFlags=UnityEngine.Rendering.ReflectionProbeClearFlags.Skybox;
                if(!Lightmapping.BakeReflectionProbe(probe,destination))throw new InvalidOperationException("Reflection capture failed: "+name);
                AssetDatabase.ImportAsset(destination,ImportAssetOptions.ForceSynchronousImport);var importer=(TextureImporter)AssetImporter.GetAtPath(destination);importer.textureShape=TextureImporterShape.TextureCube;importer.mipmapEnabled=true;importer.isReadable=true;importer.sRGBTexture=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=128;importer.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Cubemap>(destination);
            }
            Color[] Pixels(Cubemap cube)=>Enumerable.Range(0,6).SelectMany(f=>cube.GetPixels((CubemapFace)f)).ToArray();
            float Variance(Color[] pixels){double sum=0,square=0;foreach(var p in pixels){float y=p.r*.2126f+p.g*.7152f+p.b*.0722f;sum+=y;square+=y*y;}return (float)Math.Max(0,square/pixels.Length-Math.Pow(sum/pixels.Length,2));}
            try
            {
                if(layout.editPreview)layout.editPreview.SetActive(false);if(boot.tabletopRigInstance)boot.tabletopRigInstance.gameObject.SetActive(false);
                foreach(var renderer in layout.GetComponentsInChildren<Renderer>(true))if(renderer.enabled&&renderer.gameObject.activeInHierarchy&&renderer.gameObject.layer!=5&&renderer.gameObject.layer!=6&&renderer.gameObject.layer!=31)Include(renderer.gameObject);
                report.reflectedRenderers=flags.Count;Card(new Vector3(-1.5f,1.8f,-1.5f),new Vector2(1.35f,2.4f),new Color(1.65f,1.58f,1.40f));Card(new Vector3(1.7f,.8f,.6f),new Vector2(1.0f,2.7f),new Color(.48f,.65f,.80f));
                profile.assemblyReflection=Bake(probes.assembly,"AssemblyReflection");profile.parkReflection=Bake(probes.park,"ParkReflection");
                var a=Pixels(profile.assemblyReflection);var b=Pixels(profile.parkReflection);report.assemblyVariance=Variance(a);report.parkVariance=Variance(b);double delta=0;
                for(int i=0;i<a.Length;i++){var d=(Vector4)a[i]-(Vector4)b[i];delta+=d.x*d.x+d.y*d.y+d.z*d.z;}report.betweenRms=(float)Math.Sqrt(delta/(a.Length*3));
                if(report.betweenRms<.005f||report.assemblyVariance<.0001f||report.parkVariance<.0001f)throw new InvalidOperationException("Reflections still lack distinct captured scene detail: "+JsonUtility.ToJson(report));
                report.passed=true;EditorUtility.SetDirty(profile);AssetDatabase.SaveAssetIfDirty(profile);
            }
            finally
            {
                foreach(var pair in flags)if(pair.Key)GameObjectUtility.SetStaticEditorFlags(pair.Key,pair.Value);
                if(layout.editPreview)layout.editPreview.SetActive(preview);if(boot.tabletopRigInstance)boot.tabletopRigInstance.gameObject.SetActive(rig);UnityEngine.Object.DestroyImmediate(cards);foreach(var m in materials)UnityEngine.Object.DestroyImmediate(m);
                foreach(var name in new[]{"AssemblyReflection","ParkReflection"}){var importer=AssetImporter.GetAtPath(LightingFolder+"/"+name+".exr") as TextureImporter;if(importer&&importer.isReadable){importer.isReadable=false;importer.SaveAndReimport();}}
                profile.Apply(layout);AuthoredLightingProbes(layout,profile);File.WriteAllText(Path.Combine(output,"reflection-bake.json"),JsonUtility.ToJson(report,true));
            }
            CaptureLightingReview(layout,"av-after");
        }
    }
}
#endif
