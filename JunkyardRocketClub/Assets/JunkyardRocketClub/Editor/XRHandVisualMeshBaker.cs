#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string HandMeshFolder="Assets/JunkyardRocketClub/Resources/XRHandVisuals";
        sealed class HandEdge
        {public int a,b,index;public readonly List<int> opposite=new List<int>(2);}
        static void PrepareHandVisualMeshes()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before baking hand visuals.");
            if(!AssetDatabase.IsValidFolder(HandMeshFolder))AssetDatabase.CreateFolder("Assets/JunkyardRocketClub/Resources","XRHandVisuals");
            var rig=AssetDatabase.LoadAssetAtPath<GameObject>(RigPath);if(!rig)throw new InvalidOperationException("The official hand rig is missing.");
            var meshes=rig.GetComponentsInChildren<UnityEngine.XR.Hands.XRHandMeshController>(true).Select(c=>c.handMeshRenderer is SkinnedMeshRenderer skin?skin.sharedMesh:null).Where(m=>m).Distinct().ToArray();
            var entries=new List<XRHandVisualMeshes.Entry>();
            foreach(var source in meshes)
            {
                if(source.blendShapeCount>0)throw new InvalidOperationException("Hand visual baker must preserve blend shapes before supporting "+source.name);
                // One Loop step rounds the visible finger contours without
                // turning a local hand visual into a high-density avatar mesh.
                var visual=SmoothHand(source,1);visual.name=source.name+" · smooth XR silhouette";
                string path=HandMeshFolder+"/"+AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source))+".asset";
                var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(existing){EditorUtility.CopySerialized(visual,existing);UnityEngine.Object.DestroyImmediate(visual);visual=existing;EditorUtility.SetDirty(existing);}else AssetDatabase.CreateAsset(visual,path);
                entries.Add(new XRHandVisualMeshes.Entry{source=source,visual=visual});
            }
            var catalogPath=HandMeshFolder+"/HandVisualMeshes.asset";var catalog=AssetDatabase.LoadAssetAtPath<XRHandVisualMeshes>(catalogPath);
            if(!catalog){catalog=ScriptableObject.CreateInstance<XRHandVisualMeshes>();AssetDatabase.CreateAsset(catalog,catalogPath);}
            catalog.entries=entries.ToArray();EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();
        }
        static BoneWeight BlendHandWeights(IEnumerable<(BoneWeight weight,float scale)> items)
        {
            var weights=new Dictionary<int,float>();
            void Add(int bone,float value){if(value<=0)return;weights[bone]=weights.TryGetValue(bone,out float old)?old+value:value;}
            foreach(var item in items){var w=item.weight;float s=item.scale;Add(w.boneIndex0,w.weight0*s);Add(w.boneIndex1,w.weight1*s);Add(w.boneIndex2,w.weight2*s);Add(w.boneIndex3,w.weight3*s);}
            var top=weights.OrderByDescending(w=>w.Value).ThenBy(w=>w.Key).Take(4).ToArray();float total=top.Sum(w=>w.Value);var result=new BoneWeight();
            if(total<=0)return result;
            for(int i=0;i<top.Length;i++)switch(i){case 0:result.boneIndex0=top[i].Key;result.weight0=top[i].Value/total;break;case 1:result.boneIndex1=top[i].Key;result.weight1=top[i].Value/total;break;case 2:result.boneIndex2=top[i].Key;result.weight2=top[i].Value/total;break;case 3:result.boneIndex3=top[i].Key;result.weight3=top[i].Value/total;break;}
            return result;
        }
        static Mesh SmoothHand(Mesh source,int steps)
        {
            // Weld UV seams: this display shader only consumes position/normal,
            // and a continuous surface avoids seams in an inverted hull outline.
            var positions=new List<Vector3>();var weights=new List<BoneWeight>();var map=new Dictionary<Vector3Int,int>();var remap=new int[source.vertexCount];var input=source.vertices;var skin=source.boneWeights;
            for(int i=0;i<input.Length;i++)
            {
                var p=input[i];var key=new Vector3Int(Mathf.RoundToInt(p.x*1000000),Mathf.RoundToInt(p.y*1000000),Mathf.RoundToInt(p.z*1000000));
                if(!map.TryGetValue(key,out int index)){index=positions.Count;map[key]=index;positions.Add(p);weights.Add(skin[i]);}remap[i]=index;
            }
            var triangles=source.triangles.Select(i=>remap[i]).ToList();
            for(int step=0;step<steps;step++)
            {
                var edges=new Dictionary<(int,int),HandEdge>();var neighbors=positions.Select(_=>new HashSet<int>()).ToArray();
                HandEdge Edge(int a,int b){var key=a<b?(a,b):(b,a);if(!edges.TryGetValue(key,out var e)){e=new HandEdge{a=key.Item1,b=key.Item2};edges.Add(key,e);}return e;}
                for(int t=0;t<triangles.Count;t+=3)
                {
                    int a=triangles[t],b=triangles[t+1],c=triangles[t+2];Edge(a,b).opposite.Add(c);Edge(b,c).opposite.Add(a);Edge(c,a).opposite.Add(b);
                    neighbors[a].Add(b);neighbors[a].Add(c);neighbors[b].Add(a);neighbors[b].Add(c);neighbors[c].Add(a);neighbors[c].Add(b);
                }
                if(edges.Values.Any(e=>e.opposite.Count>2))throw new InvalidOperationException("Native hand has a non-manifold edge; refusing to bake a broken silhouette.");
                var nextPositions=new List<Vector3>(positions);var nextWeights=new List<BoneWeight>(weights);
                for(int i=0;i<positions.Count;i++)
                {
                    var boundary=neighbors[i].Where(n=>Edge(i,n).opposite.Count==1).ToArray();var blend=new List<(BoneWeight,float)>();Vector3 p;
                    if(boundary.Length==2){p=positions[i]*.75f+(positions[boundary[0]]+positions[boundary[1]])*.125f;blend.Add((weights[i],.75f));foreach(int n in boundary)blend.Add((weights[n],.125f));}
                    else
                    {
                        int n=neighbors[i].Count;if(n==0)continue;float beta=n==3?3f/16:3f/(8*n);p=positions[i]*(1-n*beta);blend.Add((weights[i],1-n*beta));foreach(int other in neighbors[i]){p+=positions[other]*beta;blend.Add((weights[other],beta));}
                    }
                    nextPositions[i]=p;nextWeights[i]=BlendHandWeights(blend);
                }
                foreach(var edge in edges.Values)
                {
                    edge.index=nextPositions.Count;
                    if(edge.opposite.Count==2)
                    {nextPositions.Add((positions[edge.a]+positions[edge.b])*.375f+(positions[edge.opposite[0]]+positions[edge.opposite[1]])*.125f);nextWeights.Add(BlendHandWeights(new[]{(weights[edge.a],.375f),(weights[edge.b],.375f),(weights[edge.opposite[0]],.125f),(weights[edge.opposite[1]],.125f)}));}
                    else{nextPositions.Add((positions[edge.a]+positions[edge.b])*.5f);nextWeights.Add(BlendHandWeights(new[]{(weights[edge.a],.5f),(weights[edge.b],.5f)}));}
                }
                var nextTriangles=new List<int>(triangles.Count*4);
                for(int t=0;t<triangles.Count;t+=3)
                {int a=triangles[t],b=triangles[t+1],c=triangles[t+2],ab=Edge(a,b).index,bc=Edge(b,c).index,ca=Edge(c,a).index;nextTriangles.AddRange(new[]{a,ab,ca,b,bc,ab,c,ca,bc,ab,bc,ca});}
                positions=nextPositions;weights=nextWeights;triangles=nextTriangles;
            }
            var result=new Mesh{indexFormat=positions.Count>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16};result.SetVertices(positions);result.SetTriangles(triangles,0);result.boneWeights=weights.ToArray();result.bindposes=source.bindposes;result.RecalculateNormals();result.RecalculateBounds();return result;
        }
    }
}
#endif
