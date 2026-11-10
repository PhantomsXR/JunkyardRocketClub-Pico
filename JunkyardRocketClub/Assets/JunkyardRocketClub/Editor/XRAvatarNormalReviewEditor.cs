#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static readonly string AvatarSoftOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRAvatarSoftShading"));
        [Serializable]sealed class AvatarNormalReview{public List<NormalMeshReview> meshes=new();}
        [Serializable]sealed class NormalMeshReview{public string name;public int vertices,triangles;public float flatTriangleFraction,meanCornerNormalAngle;}
        static NormalMeshReview ReviewNormals(string name,Mesh mesh)
        {
            var normals=mesh.normals;var triangles=mesh.triangles;int flat=0;double angles=0;
            for(int i=0;i<triangles.Length;i+=3)
            {
                var a=normals[triangles[i]].normalized;var b=normals[triangles[i+1]].normalized;var c=normals[triangles[i+2]].normalized;
                float ab=Vector3.Angle(a,b),bc=Vector3.Angle(b,c),ca=Vector3.Angle(c,a);if(ab<.1f&&bc<.1f&&ca<.1f)flat++;angles+=ab+bc+ca;
            }
            return new NormalMeshReview{name=name,vertices=mesh.vertexCount,triangles=triangles.Length/3,flatTriangleFraction=flat/(float)(triangles.Length/3),meanCornerNormalAngle=(float)(angles/triangles.Length)};
        }
        static void InspectAvatarNormals()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play mode before normal review.");Directory.CreateDirectory(AvatarSoftOutput);var report=new AvatarNormalReview();
            foreach(string path in new[]{"Assets/Synty/SidekickCharacters/Characters/HumanSpecies/HumanSpecies_01/HumanSpecies_01.prefab",SidekickSource})
            {
                var source=AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<SkinnedMeshRenderer>();report.meshes.Add(ReviewNormals(path+" / original",source.sharedMesh));var morphed=StaticAvatarMesh(source);report.meshes.Add(ReviewNormals(path+" / morph frozen",morphed));UnityEngine.Object.DestroyImmediate(morphed);
            }
            foreach(var entry in XRAvatarCatalog.Active.entries)
            {
                var rig=entry.prefab.GetComponent<XRTabletopAvatar>().skeleton;
                report.meshes.Add(ReviewNormals(entry.id+" / head",rig.headSkin.sharedMesh));report.meshes.Add(ReviewNormals(entry.id+" / jacket",rig.bodySkin.sharedMesh));
                CaptureAvatarPortrait(entry.prefab,Path.Combine(AvatarSoftOutput,"before-"+entry.id+".png"));
                if(entry.id=="crew"||entry.id=="fox")CaptureAvatarPortrait(entry.prefab,Path.Combine(AvatarSoftOutput,"shadowless-"+entry.id+".png"),false,true);
            }
            File.WriteAllText(Path.Combine(AvatarSoftOutput,"normal-review.json"),JsonUtility.ToJson(report,true));
        }
    }
}
#endif
