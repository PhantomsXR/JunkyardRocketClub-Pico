#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static void ConfigureFluffyCover(XRAssemblySceneLayout layout,Bounds clubhouse,XRMeadowStyle style)
        {
            var sources=Enumerable.Range(1,3).Select(n=>AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Stylized Trees Pack/Assets/Prefabs/Bushes/Bush "+n.ToString("000")+".prefab").GetComponentInChildren<MeshFilter>()).ToArray();
            foreach(var source in sources)
            {
                var importer=AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(source.sharedMesh)) as ModelImporter;
                if(importer&&!importer.isReadable){importer.isReadable=true;importer.SaveAndReimport();}
            }
            var verts=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var roots=new List<Vector4>();var triangles=new List<int>();
            var random=new System.Random(721905);float R()=>(float)random.NextDouble();
            int clumps=0,inner=0,outer=0;float innerWidth=0,outerWidth=0;
            for(int attempt=0;clumps<style.coverClumps&&attempt<style.coverClumps*100;attempt++)
            {
                float x=(R()*2-1)*.72f,z=(R()*2-1)*.58f,r=new Vector2(x/.59f,z/.475f).magnitude;
                float fade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(style.edgeFadeStart,style.edgeFadeEnd,r));
                float pathRadius=new Vector2(x/.405f,z/.315f).magnitude;
                if(r>style.edgeFadeEnd||R()>Mathf.Pow(fade,2.3f)||new Vector2(x/.315f,z/.238f).magnitude<1.15f||Mathf.Abs(pathRadius-1)<.065f||clubhouse.Contains(new Vector3(x,clubhouse.center.y,z)))continue;
                float size=Mathf.Lerp(.25f,1,fade),width=Mathf.Lerp(style.coverWidth.x,style.coverWidth.y,R())*size*(pathRadius<1?.44f:1),height=Mathf.Lerp(style.coverHeight.x,style.coverHeight.y,R())*size*(pathRadius<1?.65f:1);
                float y=r<.985f?.029f:r<1.035f?Mathf.Lerp(.0282f,.024f,Mathf.InverseLerp(.985f,1.035f,r)):Mathf.Lerp(.024f,.012f,Mathf.InverseLerp(1.035f,1.12f,r));
                var root=new Vector3(x,y,z);var yaw=Quaternion.Euler(0,R()*360,0);var mf=sources[clumps%3];var mesh=mf.sharedMesh;
                var sourceVertices=mesh.vertices.Select(v=>mf.transform.TransformPoint(v)).ToArray();var b=new Bounds(sourceVertices[0],Vector3.zero);foreach(var v in sourceVertices)b.Encapsulate(v);
                var sourceNormals=mesh.normals;var sourceUV=mesh.uv;int first=verts.Count;
                var sourceRotation=mf.transform.rotation;
                for(int i=0;i<sourceVertices.Length;i++)
                {
                    var p=sourceVertices[i]-new Vector3(b.center.x,b.min.y,b.center.z);p=Vector3.Scale(p,new Vector3(width/Mathf.Max(.001f,b.size.x),height/Mathf.Max(.001f,b.size.y),width/Mathf.Max(.001f,b.size.z)));
                    verts.Add(root+yaw*p);
                    // Preserve spherical foliage normals instead of flattening their shading.
                    normals.Add(yaw*sourceRotation*sourceNormals[i]);uv.Add(sourceUV[i]);roots.Add(new Vector4(x,y,z,height));
                }
                foreach(int index in mesh.triangles)triangles.Add(first+index);
                if(r<.84f){inner++;innerWidth+=width;}if(r>=1){outer++;outerWidth+=width;}clumps++;
            }
            var cover=new Mesh{name="Meadow · batched native Bush 001–003 groundcover",indexFormat=IndexFormat.UInt32};cover.SetVertices(verts);cover.SetNormals(normals);cover.SetUVs(0,uv);cover.SetUVs(2,roots);cover.SetTriangles(triangles,0);cover.RecalculateBounds();var bounds=cover.bounds;bounds.Expand(.12f);cover.bounds=bounds;SaveMeadowMesh(cover,"FluffyGroundcover");
            var sourceMaterial=sources[0].GetComponent<Renderer>().sharedMaterial;string path=VegetationFolder+"/FluffyGroundcover.mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(sourceMaterial);AssetDatabase.CreateAsset(material,path);}material.shader=Shader.Find("JRC/XR/Fluffy Groundcover");material.SetFloat("_Dither",.001f);material.SetFloat("_Cutoff",.35f);material.SetFloat("_ShadowFactor",.24f);material.enableInstancing=true;EditorUtility.SetDirty(material);
            var go=new GameObject("Meadow · fluffy groundcover");go.layer=2;go.transform.SetParent(layout.diorama.Root,false);go.AddComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(ParkFolder+"/Meshes/FluffyGroundcover.asset");var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;layout.GetComponent<XRMeadowField>().fluffyCover=renderer;
            System.IO.Directory.CreateDirectory(VegetationOutput);System.IO.File.WriteAllText(System.IO.Path.Combine(VegetationOutput,"groundcover-bake.json"),"{\"clumps\":"+clumps+",\"triangles\":"+triangles.Count/3+",\"innerClumps\":"+inner+",\"outerClumps\":"+outer+",\"innerMeanWidth\":"+(innerWidth/Mathf.Max(1,inner)).ToString(System.Globalization.CultureInfo.InvariantCulture)+",\"outerMeanWidth\":"+(outerWidth/Mathf.Max(1,outer)).ToString(System.Globalization.CultureInfo.InvariantCulture)+"}");
        }
    }
}
#endif
