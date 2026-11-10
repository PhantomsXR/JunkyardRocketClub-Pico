#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string GhibliArt="Assets/3D set of stylized nature - GHIBLI style/Art";
        static void ReviewGhibliAssets()
        {
            var output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRAdaptiveTabletop/FluffyGroundcover"));Directory.CreateDirectory(output);
            using var report=new StreamWriter(Path.Combine(output,"ghibli-review.txt"));
            foreach(var guid in AssetDatabase.FindAssets("t:Prefab",new[]{GhibliArt+"/Prefabs"}))
            {
                var path=AssetDatabase.GUIDToAssetPath(guid);var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var meshes=prefab.GetComponentsInChildren<MeshFilter>(true).Where(m=>m.sharedMesh).ToArray();
                report.WriteLine(prefab.name+" | triangles="+meshes.Sum(m=>Enumerable.Range(0,m.sharedMesh.subMeshCount).Sum(i=>(int)m.sharedMesh.GetIndexCount(i))/3)+" renderers="+prefab.GetComponentsInChildren<Renderer>(true).Length+" colliders="+prefab.GetComponentsInChildren<Collider>(true).Length);
                foreach(var material in prefab.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct())report.WriteLine("  "+AssetDatabase.GetAssetPath(material)+" | "+material.shader.name+" | shaderErrors="+ShaderUtil.ShaderHasError(material.shader));
            }
            var names=new[]{"Gras_01","Gras_02","Gras_03","Shrubs_01","Shrubs_02","Shrubs_03","Tree_01","Tree_02","Tree_04","Flower_01_1","Rock_01","Bush 001"};
            const int size=400;var sheet=new Texture2D(size*4,size*3,TextureFormat.RGB24,false);var image=new Texture2D(size,size,TextureFormat.RGB24,false);
            var camGO=new GameObject("Temporary GHIBLI review");var cam=camGO.AddComponent<Camera>();cam.enabled=false;cam.orthographic=true;cam.orthographicSize=.18f;cam.nearClipPlane=.005f;cam.farClipPlane=10;cam.cullingMask=1<<31;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.24f,.30f,.30f);cam.stereoTargetEye=StereoTargetEyeMask.None;cam.GetUniversalAdditionalCameraData().allowXRRendering=false;
            var rt=new RenderTexture(size,size,24){antiAliasing=4};cam.targetTexture=rt;var previous=RenderTexture.active;
            try
            {
                for(int n=0;n<names.Length;n++)
                {
                    var path=n==11?"Assets/Stylized Trees Pack/Assets/Prefabs/Bushes/Bush 001.prefab":GhibliArt+"/Prefabs/"+names[n]+".prefab";
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!prefab)continue;var go=Object.Instantiate(prefab);go.transform.position=Vector3.zero;foreach(var t in go.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;
                    try
                    {
                        var renderers=go.GetComponentsInChildren<Renderer>();var b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);
                        float s=.28f/Mathf.Max(b.size.x,Mathf.Max(b.size.y,b.size.z));go.transform.localScale*=s;go.transform.position=-b.center*s;
                        var delta=new Vector3(.28f,.20f,-.40f);cam.transform.SetPositionAndRotation(delta,Quaternion.LookRotation(-delta));cam.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,size,size),0,0);image.Apply();sheet.SetPixels(n%4*size,(2-n/4)*size,size,size,image.GetPixels());File.WriteAllBytes(Path.Combine(output,n.ToString("00")+"-"+names[n]+".png"),image.EncodeToPNG());
                    }
                    finally{Object.DestroyImmediate(go);}
                }
                sheet.Apply();File.WriteAllBytes(Path.Combine(output,"ghibli-native-contact-sheet.png"),sheet.EncodeToPNG());
            }
            finally{RenderTexture.active=previous;cam.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(image);Object.DestroyImmediate(sheet);Object.DestroyImmediate(camGO);}
        }
    }
}
#endif
