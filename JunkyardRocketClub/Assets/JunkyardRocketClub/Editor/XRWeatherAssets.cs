using UnityEditor;
using UnityEngine;
using Unity.Collections;
using UnityEngine.Rendering;
using System.Linq;
using System.Collections.Generic;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class XRWeatherAssets
    {
        static XRWeatherAssets(){EditorApplication.delayCall+=Ensure;}
        public static void Ensure()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            const string path="Assets/JunkyardRocketClub/Resources/XRLaunchPark/WeatherProfiles.asset";
            if(!AssetDatabase.LoadAssetAtPath<RocketWeatherLibrary>(path)){var profile=ScriptableObject.CreateInstance<RocketWeatherLibrary>();AssetDatabase.CreateAsset(profile,path);AssetDatabase.SaveAssets();}
            EnsureRoofSnow();
            const string audio="Assets/JunkyardRocketClub/Resources/XRLaunchPark/Audio/MeadowRain.wav";
            var importer=AssetImporter.GetAtPath(audio) as AudioImporter;if(importer&&!importer.forceToMono){importer.forceToMono=true;var settings=importer.defaultSampleSettings;settings.loadType=AudioClipLoadType.CompressedInMemory;settings.compressionFormat=AudioCompressionFormat.Vorbis;settings.quality=.6f;importer.defaultSampleSettings=settings;importer.SaveAndReimport();}
        }
        static void EnsureRoofSnow()
        {
            const string path="Assets/JunkyardRocketClub/Resources/XRLaunchPark/Meshes/RoofSnow.asset";
            if(AssetDatabase.LoadAssetAtPath<Mesh>(path))return;
            var stage=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JunkyardRocketClub/Prefabs/Tabletop/XRAssemblyStage.prefab");if(!stage)return;
            var renderer=stage.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r=>r.name=="Park · Teal");if(!renderer)return;
            var source=renderer.GetComponent<MeshFilter>().sharedMesh;var vertices=new List<Vector3>();
            using(var snapshot=MeshUtility.AcquireReadOnlyMeshData(source))
            using(var points=new NativeArray<Vector3>(source.vertexCount,Allocator.Temp))
            {
                var data=snapshot[0];data.GetVertices(points);float top=points.Max(p=>renderer.transform.TransformPoint(p).y),bottom=points.Min(p=>renderer.transform.TransformPoint(p).y),threshold=top-(top-bottom)*.3f;
                var up=renderer.transform.InverseTransformDirection(Vector3.up).normalized;var offset=up*(.0006f/Mathf.Max(.01f,renderer.transform.lossyScale.y));
                var wide=data.indexFormat==IndexFormat.UInt32;var shortIndices=wide?default:data.GetIndexData<ushort>();var longIndices=wide?data.GetIndexData<uint>():default;
                for(int slot=0;slot<data.subMeshCount;slot++)
                {
                    var sub=data.GetSubMesh(slot);if(sub.topology!=MeshTopology.Triangles)continue;
                    int Index(int at)=>sub.baseVertex+(wide?(int)longIndices[at]:shortIndices[at]);
                    for(int i=sub.indexStart;i<sub.indexStart+sub.indexCount;i+=3)
                    {
                        var a=points[Index(i)];var b=points[Index(i+1)];var c=points[Index(i+2)];var normal=renderer.transform.TransformDirection(Vector3.Cross(b-a,c-a).normalized);
                        if(normal.y<.4f||renderer.transform.TransformPoint((a+b+c)/3).y<threshold)continue;
                        vertices.Add(a+offset);vertices.Add(b+offset);vertices.Add(c+offset);
                    }
                }
            }
            if(vertices.Count==0)return;var mesh=new Mesh{name="Roof snow · prebuilt only upward roof faces"};mesh.SetVertices(vertices);mesh.SetTriangles(Enumerable.Range(0,vertices.Count).ToArray(),0);mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);AssetDatabase.SaveAssetIfDirty(mesh);
        }

    }
}
