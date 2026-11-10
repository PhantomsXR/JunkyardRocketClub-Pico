#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using TMPro;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string SidekickSource="Assets/Synty/SidekickCharacters/Characters/Starter/Starter_02/Starter_02.prefab";
        static readonly string SidekickOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRSyntySidekick"));
        [Serializable]sealed class SidekickAudit{public List<SidekickModelAudit> models=new();}
        [Serializable]sealed class SidekickModelAudit{public string path;public bool humanoid;public string[] bones;public Vector3 head,eyes,leftWrist,rightWrist;public int renderers,vertices,triangles;public bool readable;public Bounds bounds;}
        static void InspectSidekick()
        {
            Directory.CreateDirectory(SidekickOutput);var audit=new SidekickAudit();
            foreach(string guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/Synty/SidekickCharacters/Characters"}))
            {
                var path=AssetDatabase.GUIDToAssetPath(guid);var instance=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var skin=instance.GetComponentInChildren<SkinnedMeshRenderer>(true);var animator=instance.GetComponentInChildren<Animator>(true);var all=instance.GetComponentsInChildren<Transform>(true);
                    Vector3 Position(string name)=>all.FirstOrDefault(t=>t.name==name)?.position??Vector3.zero;
                    audit.models.Add(new SidekickModelAudit{path=path,humanoid=animator&&animator.avatar&&animator.avatar.isHuman,bones=all.Select(t=>t.name).ToArray(),head=Position("head"),eyes=Position("eye_l"),leftWrist=Position("hand_l"),rightWrist=Position("hand_r"),renderers=instance.GetComponentsInChildren<Renderer>(true).Length,vertices=skin.sharedMesh.vertexCount,triangles=skin.sharedMesh.triangles.Length/3,readable=skin.sharedMesh.isReadable,bounds=skin.sharedMesh.bounds});
                }
                finally{PrefabUtility.UnloadPrefabContents(instance);}
            }
            File.WriteAllText(Path.Combine(SidekickOutput,"source-audit.json"),JsonUtility.ToJson(audit,true));
        }
        static void PreviewSidekickSources()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play mode before source preview.");
            Directory.CreateDirectory(SidekickOutput);
            foreach(string guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/Synty/SidekickCharacters/Characters"}))
            {
                var path=AssetDatabase.GUIDToAssetPath(guid);var root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));var original=root.GetComponentInChildren<SkinnedMeshRenderer>();
                var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                // The baked presets use the colour atlas next to their material.
                string textureGuid=AssetDatabase.FindAssets("t:Texture2D",new[]{Path.GetDirectoryName(path)+"/Textures"}).First();material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(textureGuid)));material.SetColor("_BaseColor",Color.white);original.sharedMaterial=material;
                foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;root.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                var cameraObject=new GameObject("Sidekick source audit camera");var camera=cameraObject.AddComponent<Camera>();camera.cullingMask=1<<31;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.23f,.29f,.31f);camera.fieldOfView=34;camera.nearClipPlane=.01f;camera.farClipPlane=10;camera.stereoTargetEye=StereoTargetEyeMask.None;cameraObject.transform.SetPositionAndRotation(new Vector3(.75f,1.45f,3.0f),Quaternion.LookRotation(new Vector3(-.75f,-.5f,-3.0f)));
                var lightObject=new GameObject("Sidekick audit key");var key=lightObject.AddComponent<Light>();key.type=LightType.Directional;key.intensity=2;key.cullingMask=1<<31;lightObject.transform.rotation=Quaternion.Euler(35,-25,0);
                var texture=new RenderTexture(700,850,24);var previous=RenderTexture.active;
                try{camera.targetTexture=texture;camera.Render();RenderTexture.active=texture;var image=new Texture2D(700,850,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,700,850),0,0);image.Apply();File.WriteAllBytes(Path.Combine(SidekickOutput,"source-"+root.name.Replace("(Clone)","")+".png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);}
                finally{RenderTexture.active=previous;camera.targetTexture=null;texture.Release();UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(cameraObject);UnityEngine.Object.DestroyImmediate(lightObject);UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(material);}
            }
        }
        static void PrepareSidekickAvatar()
        {PrepareAvatarLibrary();}
        static GameObject BuildSidekickAvatar(string bodySource,string headFolder,string output,string target,Color clothing,float styleMix)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play mode before preparing Sidekick avatars.");
            Directory.CreateDirectory(output);AssetDatabase.Refresh();
            var old=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JunkyardRocketClub/Prefabs/Tabletop/XRTabletopAvatar.prefab");var font=old.GetComponent<XRTabletopAvatar>().nameTag.font;
            var root=new GameObject("XRTabletopAvatar");root.layer=2;var avatar=root.AddComponent<XRTabletopAvatar>();var temporaryMeshes=new List<Mesh>();
            Transform Anchor(string name){var value=new GameObject(name).transform;value.SetParent(root.transform,false);value.gameObject.layer=2;return value;}
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(bodySource);if(!source)throw new InvalidOperationException("The licensed Sidekick source prefab has not been imported.");
            var model=(GameObject)PrefabUtility.InstantiatePrefab(source);PrefabUtility.UnpackPrefabInstance(model,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);model.name="Synty Sidekick · Sci-fi civilian";model.transform.SetParent(root.transform,false);model.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);model.transform.localScale=Vector3.one;
            try
            {
                var all=model.GetComponentsInChildren<Transform>(true);foreach(var t in all)t.gameObject.layer=2;
                Transform Bone(string name)=>all.FirstOrDefault(t=>t.name==name)??throw new InvalidOperationException("Missing Sidekick bone "+name);
                var mapped=all.GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
                Transform MapBone(Transform sourceBone)
                {
                    if(mapped.TryGetValue(sourceBone.name,out var found))return found;
                    var parent=MapBone(sourceBone.parent);var copy=new GameObject(sourceBone.name).transform;copy.gameObject.layer=2;copy.SetParent(parent,false);copy.SetLocalPositionAndRotation(sourceBone.localPosition,sourceBone.localRotation);copy.localScale=sourceBone.localScale;mapped.Add(copy.name,copy);return copy;
                }
                var headSource=AssetDatabase.LoadAssetAtPath<GameObject>(headFolder+"/"+Path.GetFileName(headFolder)+".prefab").GetComponentInChildren<SkinnedMeshRenderer>(true);
                var original=model.GetComponentInChildren<SkinnedMeshRenderer>(true);var bodyMesh=StaticAvatarMesh(original,headSource);temporaryMeshes.Add(bodyMesh);var mesh=bodyMesh;var originalBones=original.bones;
                var positions=mesh.vertices;var weights=mesh.boneWeights;var uv=mesh.uv;var normals=mesh.normals;var tangents=mesh.tangents;
                int Group(Transform bone)
                {
                    for(var t=bone;t&&t!=model.transform;t=t.parent)
                    {
                        string name=t.name;
                        if(name.Contains("Attach")||name.StartsWith("thigh_")||name.StartsWith("calf_")||name.StartsWith("foot_"))return 6;
                        if(name=="head"||name=="neck_01")return 0;
                        if(name=="hand_l")return 4;if(name=="hand_r")return 5;
                        if(name=="clavicle_l"||name=="upperarm_l"||name=="lowerarm_l")return 2;
                        if(name=="clavicle_r"||name=="upperarm_r"||name=="lowerarm_r")return 3;
                    }
                    return 1;
                }
                var boneGroups=originalBones.Select(Group).ToArray();var groups=Enumerable.Range(0,6).Select(_=>new List<int>()).ToArray();var triangles=mesh.triangles;float waist=Bone("pelvis").position.y+.015f;var scores=new float[7];
                for(int i=0;i<triangles.Length;i+=3)
                {
                    var center=(positions[triangles[i]]+positions[triangles[i+1]]+positions[triangles[i+2]])/3;if(original.transform.TransformPoint(center).y<waist)continue;Array.Clear(scores,0,scores.Length);
                    for(int k=0;k<3;k++){var w=weights[triangles[i+k]];scores[boneGroups[w.boneIndex0]]+=w.weight0;scores[boneGroups[w.boneIndex1]]+=w.weight1;scores[boneGroups[w.boneIndex2]]+=w.weight2;scores[boneGroups[w.boneIndex3]]+=w.weight3;}
                    int best=0;for(int j=1;j<7;j++)if(scores[j]>scores[best])best=j;if(best==6)continue;for(int k=0;k<3;k++)groups[best].Add(triangles[i+k]);
                }
                var materials=new Material[4];var shader=Shader.Find("JunkyardRocketClub/XR/SidekickAvatar");if(!shader)throw new InvalidOperationException("Sidekick MR shader is missing.");
                var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:Texture2D",new[]{Path.GetDirectoryName(bodySource)+"/Textures"}).First()));
                for(int seat=0;seat<4;seat++)
                {
                    string file=output+"/SidekickSeat"+(seat+1)+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(file);
                    if(!material){material=new Material(shader);AssetDatabase.CreateAsset(material,file);}material.shader=shader;material.SetTexture("_BaseMap",texture);material.SetColor("_BaseColor",XRSharedArenaLayout.SeatColors[seat]);material.SetFloat("_SeatTint",0);material.SetColor("_ClothingColor",clothing);material.SetFloat("_StyleMix",styleMix);material.enableInstancing=true;EditorUtility.SetDirty(material);materials[seat]=material;
                }
                foreach(var material in materials)StyleAvatarMaterial(material,false);
                var skins=new SkinnedMeshRenderer[6];string[] names={"Head","Jacket","Left arm","Right arm","Left glove","Right glove"};
                var headMesh=StaticAvatarMesh(headSource);temporaryMeshes.Add(headMesh);
                var headTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:Texture2D",new[]{headFolder+"/Textures"}).First()));
                var headMaterial=AssetDatabase.LoadAssetAtPath<Material>(output+"/SidekickHead.mat");if(!headMaterial){headMaterial=new Material(shader);AssetDatabase.CreateAsset(headMaterial,output+"/SidekickHead.mat");}headMaterial.shader=shader;headMaterial.SetColor("_BaseColor",Color.white);headMaterial.SetTexture("_BaseMap",headTexture);headMaterial.enableInstancing=true;EditorUtility.SetDirty(headMaterial);
                StyleAvatarMaterial(headMaterial,true);
                for(int part=0;part<6;part++)
                {
                    // Heads and outfits are independent, mapped onto the same source rig.
                    if(part==0)
                    {
                        mesh=headMesh;originalBones=headSource.bones;positions=mesh.vertices;weights=mesh.boneWeights;uv=mesh.uv;normals=mesh.normals;tangents=mesh.tangents;groups[0].Clear();
                        int HeadGroup(Transform bone){for(var t=bone;t;t=t.parent)if(t.name=="head"||t.name=="neck_01")return 0;return 1;}
                        var headGroups=originalBones.Select(HeadGroup).ToArray();var headTriangles=mesh.triangles;
                        for(int i=0;i<headTriangles.Length;i+=3)
                        {
                            Array.Clear(scores,0,scores.Length);for(int k=0;k<3;k++){var w=weights[headTriangles[i+k]];scores[headGroups[w.boneIndex0]]+=w.weight0;scores[headGroups[w.boneIndex1]]+=w.weight1;scores[headGroups[w.boneIndex2]]+=w.weight2;scores[headGroups[w.boneIndex3]]+=w.weight3;}
                            if(scores[0]>scores.Skip(1).Max())for(int k=0;k<3;k++)groups[0].Add(headTriangles[i+k]);
                        }
                    }
                    else{mesh=bodyMesh;originalBones=original.bones;positions=mesh.vertices;weights=mesh.boneWeights;uv=mesh.uv;normals=mesh.normals;tangents=mesh.tangents;}
                    var oldIndices=groups[part].Distinct().OrderBy(v=>v).ToArray();if(oldIndices.Length==0)throw new InvalidOperationException("Sidekick group has no geometry: "+names[part]);
                    var indices=oldIndices.Select((oldIndex,index)=>(oldIndex,index)).ToDictionary(p=>p.oldIndex,p=>p.index);var usedBones=new HashSet<int>();
                    foreach(int vertex in oldIndices){var w=weights[vertex];if(w.weight0>0)usedBones.Add(w.boneIndex0);if(w.weight1>0)usedBones.Add(w.boneIndex1);if(w.weight2>0)usedBones.Add(w.boneIndex2);if(w.weight3>0)usedBones.Add(w.boneIndex3);}
                    var boneIndices=usedBones.OrderBy(v=>v).ToArray();var remap=boneIndices.Select((oldIndex,index)=>(oldIndex,index)).ToDictionary(p=>p.oldIndex,p=>p.index);
                    var compact=new Mesh{name="Sidekick MR · "+names[part]};compact.vertices=oldIndices.Select(v=>positions[v]).ToArray();compact.uv=oldIndices.Select(v=>uv[v]).ToArray();
                    if(normals.Length==positions.Length)compact.normals=oldIndices.Select(v=>normals[v]).ToArray();if(tangents.Length==positions.Length)compact.tangents=oldIndices.Select(v=>tangents[v]).ToArray();
                    compact.boneWeights=oldIndices.Select(v=>{var w=weights[v];w.boneIndex0=w.weight0>0?remap[w.boneIndex0]:0;w.boneIndex1=w.weight1>0?remap[w.boneIndex1]:0;w.boneIndex2=w.weight2>0?remap[w.boneIndex2]:0;w.boneIndex3=w.weight3>0?remap[w.boneIndex3]:0;return w;}).ToArray();
                    compact.bindposes=boneIndices.Select(v=>mesh.bindposes[v]).ToArray();compact.colors32=oldIndices.Select(_=>new Color32(part==0?(byte)0:(byte)255,0,0,255)).ToArray();compact.triangles=groups[part].Select(v=>indices[v]).ToArray();compact.RecalculateBounds();
                    var skinBones=boneIndices.Select(v=>MapBone(originalBones[v])).ToArray();
                    string file=output+"/Sidekick-"+part+".asset";
                    // A fresh native Mesh avoids Unity retaining old GPU skinning buffer
                    // strides after an editor regeneration changes the vertex count.
                    if(AssetDatabase.LoadAssetAtPath<Mesh>(file))AssetDatabase.DeleteAsset(file);AssetDatabase.CreateAsset(compact,file);
                    var go=new GameObject("Sidekick · "+names[part]);go.layer=2;go.transform.SetParent(original.transform,false);var skin=go.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=compact;skin.bones=skinBones;skin.rootBone=original.rootBone;skin.sharedMaterial=part==0?headMaterial:materials[0];skin.quality=SkinQuality.Bone4;skin.shadowCastingMode=part<4?ShadowCastingMode.On:ShadowCastingMode.Off;skin.receiveShadows=true;skin.localBounds=original.localBounds;skins[part]=skin;
                }
                UnityEngine.Object.DestroyImmediate(original);foreach(var animator in model.GetComponentsInChildren<Animator>(true))UnityEngine.Object.DestroyImmediate(animator);
                avatar.head=Anchor("Head");avatar.torso=Anchor("Torso");avatar.leftHand=Anchor("Left Hand");avatar.rightHand=Anchor("Right Hand");
                var rig=root.AddComponent<XRSidekickAvatarRig>();avatar.skeleton=rig;rig.model=model.transform;rig.headBone=Bone("head");rig.leftUpper=Bone("upperarm_l");rig.leftLower=Bone("lowerarm_l");rig.leftWrist=Bone("hand_l");rig.rightUpper=Bone("upperarm_r");rig.rightLower=Bone("lowerarm_r");rig.rightWrist=Bone("hand_r");
                Transform[] Digits(string side)=>new[]{"thumb","index","middle","ring","pinky"}.SelectMany(f=>Enumerable.Range(1,3).Select(n=>Bone(f+"_0"+n+"_"+side))).ToArray();rig.leftDigits=Digits("l");rig.rightDigits=Digits("r");
                rig.eyeOffset=rig.headBone.InverseTransformPoint((Bone("eye_l").position+Bone("eye_r").position)*.5f);rig.seatMaterials=materials;rig.headMaterial=headMaterial;
                rig.headSkin=skins[0];rig.bodySkin=skins[1];rig.leftArmSkin=skins[2];rig.rightArmSkin=skins[3];rig.leftHandSkin=skins[4];rig.rightHandSkin=skins[5];
                XRAvatarHand Hand(bool left,Transform hand,SkinnedMeshRenderer skin)
                {
                    var data=hand.gameObject.AddComponent<XRAvatarHand>();data.left=left;data.skeletonOnly=true;data.palm=skin.transform;data.fingers=skin;
                    var mode=new GameObject("Controller input mode").transform;mode.SetParent(hand,false);mode.gameObject.layer=2;mode.gameObject.SetActive(false);data.controller=mode;return data;
                }
                avatar.leftFingers=Hand(true,avatar.leftHand,skins[4]);avatar.rightFingers=Hand(false,avatar.rightHand,skins[5]);avatar.seatTint=skins.Cast<Renderer>().ToArray();
                var name=Anchor("Name Tag");avatar.nameTag=name.gameObject.AddComponent<TextMeshPro>();avatar.nameTag.font=font;avatar.nameTag.fontSize=2.1f;avatar.nameTag.richText=false;avatar.nameTag.alignment=TextAlignmentOptions.Center;avatar.nameTag.rectTransform.sizeDelta=new Vector2(.30f,.06f);avatar.nameTag.text="XR PLAYER";avatar.nameTag.overflowMode=TextOverflowModes.Ellipsis;
                PrefabUtility.SaveAsPrefabAsset(root,target);
                var counts=skins.Select(s=>new{part=s.name,vertices=s.sharedMesh.vertexCount,triangles=s.sharedMesh.triangles.Length/3,bones=s.bones.Length}).ToArray();
                Directory.CreateDirectory(AvatarSystemOutput);File.WriteAllText(Path.Combine(AvatarSystemOutput,Path.GetFileName(output)+"-meshes.txt"),string.Join("\n",counts.Select(p=>p.part+": "+p.vertices+" vertices, "+p.triangles+" triangles, "+p.bones+" bones")));
                AssetDatabase.SaveAssets();
            }
            finally{UnityEngine.Object.DestroyImmediate(root);foreach(var temporary in temporaryMeshes)UnityEngine.Object.DestroyImmediate(temporary);}
            return AssetDatabase.LoadAssetAtPath<GameObject>(target);
        }
    }
}
#endif
