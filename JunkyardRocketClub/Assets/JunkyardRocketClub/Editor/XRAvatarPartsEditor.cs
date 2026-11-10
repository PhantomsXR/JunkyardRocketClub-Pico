#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string PartsFolder="Assets/JunkyardRocketClub/Prefabs/Tabletop/AvatarParts";
        const string CharacterFolder="Assets/Synty/SidekickCharacters/Characters/";
        static readonly string PartsOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRAvatarBuilder"));
        static Dictionary<string,string> ReadSidekickParts(string folder)
        {
            string name=Path.GetFileName(folder);var text=File.ReadAllText(CharacterFolder+folder+"/"+name+".sk");
            return Regex.Matches(text,@"- Name: ([^\r\n]+)\s+PartType: ([^\r\n]+)").Cast<Match>().ToDictionary(m=>m.Groups[2].Value,m=>m.Groups[1].Value);
        }
        static XRAvatarParts.Bone DescribeBone(Transform bone)=>new(){name=bone.name,parent=bone.parent?bone.parent.name:"",position=bone.localPosition,rotation=bone.localRotation,scale=bone.localScale};
        static XRAvatarParts.Skin BuildAvatarPart(string file,IEnumerable<string> names,SkinnedMeshRenderer proportions,Material material,bool clothing)
        {
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var tangents=new List<Vector4>();var uv=new List<Vector2>();var weights=new List<BoneWeight>();var triangles=new List<int>();var bones=new List<XRAvatarParts.Bone>();var bindposes=new List<Matrix4x4>();var boneIds=new Dictionary<string,int>();var hierarchy=new Dictionary<string,XRAvatarParts.Bone>();
            foreach(string name in names)
            {
                string path=AssetDatabase.FindAssets(name+" t:Model",new[]{"Assets/Synty/SidekickCharacters/Resources/Meshes"}).Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p=>Path.GetFileNameWithoutExtension(p)==name);
                if(path==null)throw new InvalidOperationException("Missing licensed modular part: "+name);
                var source=AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<SkinnedMeshRenderer>(true);if(!source)throw new InvalidOperationException("Modular part has no skinned renderer: "+name);
                var mesh=StaticAvatarMesh(source,proportions);
                try
                {
                    int offset=vertices.Count;var matrix=source.transform.localToWorldMatrix;var normalMatrix=matrix.inverse.transpose;
                    vertices.AddRange(mesh.vertices.Select(v=>matrix.MultiplyPoint3x4(v)));normals.AddRange(mesh.normals.Select(n=>normalMatrix.MultiplyVector(n).normalized));uv.AddRange(mesh.uv);
                    var sourceTangents=mesh.tangents;tangents.AddRange(sourceTangents.Length==mesh.vertexCount?sourceTangents.Select(t=>{var n=matrix.MultiplyVector(new Vector3(t.x,t.y,t.z)).normalized;return new Vector4(n.x,n.y,n.z,t.w);}):Enumerable.Repeat(new Vector4(1,0,0,1),mesh.vertexCount));
                    int[] remap=new int[source.bones.Length];
                    for(int b=0;b<source.bones.Length;b++)
                    {
                        var bone=source.bones[b];if(!boneIds.TryGetValue(bone.name,out int index)){index=bones.Count;boneIds.Add(bone.name,index);bones.Add(DescribeBone(bone));bindposes.Add(bone.worldToLocalMatrix);}remap[b]=index;
                        for(var parent=bone;parent;parent=parent.parent)hierarchy.TryAdd(parent.name,DescribeBone(parent));
                    }
                    weights.AddRange(mesh.boneWeights.Select(w=>{w.boneIndex0=remap[w.boneIndex0];w.boneIndex1=remap[w.boneIndex1];w.boneIndex2=remap[w.boneIndex2];w.boneIndex3=remap[w.boneIndex3];return w;}));triangles.AddRange(mesh.triangles.Select(t=>t+offset));
                }
                finally{UnityEngine.Object.DestroyImmediate(mesh);}
            }
            if(vertices.Count==0)return null;
            var used=new HashSet<int>();foreach(var w in weights){if(w.weight0>0)used.Add(w.boneIndex0);if(w.weight1>0)used.Add(w.boneIndex1);if(w.weight2>0)used.Add(w.boneIndex2);if(w.weight3>0)used.Add(w.boneIndex3);}var usedIndices=used.OrderBy(i=>i).ToArray();var compact=usedIndices.Select((old,index)=>(old,index)).ToDictionary(p=>p.old,p=>p.index);
            var compactWeights=weights.Select(w=>{w.boneIndex0=w.weight0>0?compact[w.boneIndex0]:0;w.boneIndex1=w.weight1>0?compact[w.boneIndex1]:0;w.boneIndex2=w.weight2>0?compact[w.boneIndex2]:0;w.boneIndex3=w.weight3>0?compact[w.boneIndex3]:0;return w;}).ToArray();
            var result=new Mesh{name=Path.GetFileNameWithoutExtension(file)};result.SetVertices(vertices);result.SetNormals(normals);result.SetTangents(tangents);result.SetUVs(0,uv);result.boneWeights=compactWeights;result.bindposes=usedIndices.Select(i=>bindposes[i]).ToArray();result.colors32=Enumerable.Repeat(new Color32(clothing?(byte)255:(byte)0,0,0,255),vertices.Count).ToArray();result.SetTriangles(triangles,0);result.RecalculateBounds();
            if(result.bounds.size.magnitude>5)throw new InvalidOperationException("Unexpected modular part units: "+file+" "+result.bounds);
            Directory.CreateDirectory(Path.GetDirectoryName(file));if(AssetDatabase.LoadAssetAtPath<Mesh>(file))AssetDatabase.DeleteAsset(file);AssetDatabase.CreateAsset(result,file);
            return new XRAvatarParts.Skin{mesh=result,material=material,bones=usedIndices.Select(i=>bones[i]).ToArray(),hierarchy=hierarchy.Values.ToArray()};
        }
        [MenuItem("Junkyard Rocket Club/XR Hologram/Prepare modular avatar parts (no build)")]
        static void PrepareModularAvatars()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play mode before building modular avatar assets.");Directory.CreateDirectory(PartsFolder);Directory.CreateDirectory(PartsOutput);AssetDatabase.Refresh();
            var entries=new List<XRAvatarParts.Part>();
            string[] heads=Enumerable.Range(1,4).Select(i=>"HumanSpecies/HumanSpecies_0"+i).ToArray();
            SkinnedMeshRenderer HeadSource(int i)=>AssetDatabase.LoadAssetAtPath<GameObject>(CharacterFolder+heads[i]+"/HumanSpecies_0"+(i+1)+".prefab").GetComponentInChildren<SkinnedMeshRenderer>(true);
            Material Material(string id,string character,bool head)
            {
                string path=PartsFolder+"/"+id+".mat";var value=AssetDatabase.LoadAssetAtPath<Material>(path);if(!value){value=new Material(Shader.Find("JunkyardRocketClub/XR/SidekickAvatar"));AssetDatabase.CreateAsset(value,path);}
                string texture=AssetDatabase.FindAssets("t:Texture2D",new[]{CharacterFolder+character+"/Textures"}).Select(AssetDatabase.GUIDToAssetPath).First();value.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(texture));value.SetColor("_BaseColor",Color.white);value.SetFloat("_SeatTint",0);value.SetFloat("_StyleMix",0);StyleAvatarMaterial(value,head);return value;
            }
            XRAvatarParts.Part Add(string id,string title,XRAvatarParts.Kind kind,string materialSource,bool clothing,Func<int,string[][]> meshNames)
            {
                var part=new XRAvatarParts.Part{id=id,title=title,kind=kind};var variants=new List<XRAvatarParts.Variant>();var material=Material(kind+"-"+id,materialSource,!clothing);
                for(int h=0;h<4;h++)
                {
                    var skins=meshNames(h).Select((names,slot)=>BuildAvatarPart(PartsFolder+"/"+kind+"-"+id+"-h0"+(h+1)+"-"+slot+".asset",names,HeadSource(h),material,clothing)).ToArray();variants.Add(new XRAvatarParts.Variant{head="h0"+(h+1),skins=skins});
                }
                part.variants=variants.ToArray();entries.Add(part);return part;
            }
            string[] faceTypes={"Head","EarLeft","EarRight","EyeLeft","EyeRight","EyebrowLeft","EyebrowRight","Nose","Teeth","Tongue"};
            for(int h=0;h<4;h++)
            {
                int index=h;var map=ReadSidekickParts(heads[h]);
                var part=Add("h0"+(h+1),new[]{"清爽面容","柔和面容","厚实面容","俊朗面容"}[h],XRAvatarParts.Kind.Head,heads[h],false,_=>new[]{faceTypes.Where(map.ContainsKey).Select(k=>map[k]).ToArray()});
                // Faces only need their own body morph. Other slots carry all four fits.
                part.variants=part.variants.Where(v=>v.head=="h0"+(index+1)).ToArray();
                Add("hair0"+(h+1),new[]{"侧分短发","高束盘发","利落短发","蓬松卷发"}[h],XRAvatarParts.Kind.Hair,heads[h],false,_=>new[]{new[]{map["Hair"]}});
            }
            entries.Add(new XRAvatarParts.Part{id="none",title="无发型",kind=XRAvatarParts.Kind.Hair});entries.Add(new XRAvatarParts.Part{id="none",title="无胡须",kind=XRAvatarParts.Kind.Beard});
            for(int h=2;h<4;h++){var map=ReadSidekickParts(heads[h]);Add("beard0"+(h-1),h==2?"浓密胡须":"短络腮胡",XRAvatarParts.Kind.Beard,heads[h],false,_=>new[]{new[]{map["FacialHair"]}});}
            foreach(var spec in new[]{(id:"flight",title:"飞行服",source:"Starter/Starter_02"),(id:"knight",title:"复古护甲",source:"Starter/Starter_01")})
            {
                var map=ReadSidekickParts(spec.source);
                Add(spec.id,spec.title,XRAvatarParts.Kind.Outfit,spec.source,true,_=>new[]{new[]{map["Torso"]},new[]{map["ArmUpperLeft"],map["ArmLowerLeft"]},new[]{map["ArmUpperRight"],map["ArmLowerRight"]}});
                Add(spec.id,spec.title=="飞行服"?"飞行手套":"护甲手套",XRAvatarParts.Kind.Gloves,spec.source,true,_=>new[]{new[]{map["HandLeft"]},new[]{map["HandRight"]}});
            }
            entries.Add(new XRAvatarParts.Part{id="none",title="无头饰",kind=XRAvatarParts.Kind.Accessory});
            foreach(var spec in new[]{(id:"fox",title:"白狐面具",source:"Starter/Starter_02"),(id:"helmet",title:"骑士头盔",source:"Starter/Starter_01"),(id:"hood",title:"紫色头罩",source:"Starter/Starter_03")})
            {var map=ReadSidekickParts(spec.source);var part=Add(spec.id,spec.title,XRAvatarParts.Kind.Accessory,spec.source,false,_=>new[]{new[]{map["AttachmentHead"]}});part.hidesHair=true;}
            foreach(var colour in new[]{(id:"original",title:"原色",value:Color.white,tint:0f),(id:"teal",title:"湖绿",value:new Color(.38f,.67f,.64f),tint:.7f),(id:"ivory",title:"象牙白",value:new Color(.84f,.86f,.72f),tint:.82f),(id:"berry",title:"浆果",value:new Color(.60f,.30f,.39f),tint:.74f),(id:"coral",title:"珊瑚",value:new Color(.9f,.42f,.25f),tint:.74f),(id:"sage",title:"鼠尾草",value:new Color(.46f,.65f,.42f),tint:.7f)})entries.Add(new XRAvatarParts.Part{id=colour.id,title=colour.title,kind=XRAvatarParts.Kind.Palette,colour=colour.value,tint=colour.tint});
            const string path="Assets/JunkyardRocketClub/Resources/XRAvatars/Parts.asset";var library=AssetDatabase.LoadAssetAtPath<XRAvatarParts>(path);if(!library){library=ScriptableObject.CreateInstance<XRAvatarParts>();AssetDatabase.CreateAsset(library,path);}library.parts=entries.ToArray();EditorUtility.SetDirty(library);AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(PartsOutput,"parts.txt"),string.Join("\n",entries.Select(e=>e.kind+" / "+e.id+" / "+e.title+" / "+e.variants.Sum(v=>v.skins.Where(s=>s!=null).Sum(s=>s.mesh.triangles.Length/3))+" variant triangles")));
        }
    }
}
#endif
