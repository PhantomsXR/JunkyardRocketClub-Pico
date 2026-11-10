#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static readonly string AvatarSystemOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRAvatarSystem"));
        // Freeze the preset's body/face morphs into the generated mesh. Copying just
        // mesh.vertices silently discards Synty's body type, build and face settings.
        static Mesh StaticAvatarMesh(SkinnedMeshRenderer source,SkinnedMeshRenderer proportions=null)
        {
            var mesh=UnityEngine.Object.Instantiate(source.sharedMesh);var vertices=mesh.vertices;var normals=mesh.normals;var tangents=mesh.tangents;
            for(int shape=0;shape<mesh.blendShapeCount;shape++)
            {
                int reference=proportions?proportions.sharedMesh.GetBlendShapeIndex(mesh.GetBlendShapeName(shape)):-1;
                float weight=reference>=0?proportions.GetBlendShapeWeight(reference):source.GetBlendShapeWeight(shape);if(Mathf.Abs(weight)<.0001f)continue;
                int count=mesh.GetBlendShapeFrameCount(shape),upper=0;while(upper<count-1&&mesh.GetBlendShapeFrameWeight(shape,upper)<weight)upper++;
                float low=upper==0?0:mesh.GetBlendShapeFrameWeight(shape,upper-1),high=mesh.GetBlendShapeFrameWeight(shape,upper);float t=(weight-low)/Mathf.Max(.0001f,high-low);
                var dv=new Vector3[vertices.Length];var dn=new Vector3[vertices.Length];var dt=new Vector3[vertices.Length];mesh.GetBlendShapeFrameVertices(shape,upper,dv,dn,dt);
                var lv=new Vector3[vertices.Length];var ln=new Vector3[vertices.Length];var lt=new Vector3[vertices.Length];if(upper>0)mesh.GetBlendShapeFrameVertices(shape,upper-1,lv,ln,lt);
                for(int i=0;i<vertices.Length;i++){vertices[i]+=Vector3.LerpUnclamped(lv[i],dv[i],t);if(normals.Length==vertices.Length)normals[i]+=Vector3.LerpUnclamped(ln[i],dn[i],t);if(tangents.Length==vertices.Length){var tangent=Vector3.LerpUnclamped(lt[i],dt[i],t);tangents[i]+=new Vector4(tangent.x,tangent.y,tangent.z,0);}}
            }
            mesh.vertices=vertices;if(normals.Length==vertices.Length)mesh.normals=normals.Select(v=>v.normalized).ToArray();if(tangents.Length==vertices.Length)mesh.tangents=tangents;mesh.ClearBlendShapes();mesh.RecalculateBounds();return mesh;
        }
        [MenuItem("Junkyard Rocket Club/XR Hologram/Prepare selectable avatar library (no build)")]
        static void PrepareAvatarLibrary()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play mode before generating the avatar library.");
            const string vendor="Assets/Synty/SidekickCharacters/Characters/",resources="Assets/JunkyardRocketClub/Resources/XRAvatars",generated="Assets/JunkyardRocketClub/Prefabs/Tabletop/AvatarLibrary";
            Directory.CreateDirectory(resources);Directory.CreateDirectory(generated);Directory.CreateDirectory(AvatarSystemOutput);AssetDatabase.Refresh();
            var presets=new[]{
                (id:"crew",title:"林间领航员",description:"短发 · 轻装飞行服",head:"HumanSpecies/HumanSpecies_01",body:"Starter/Starter_02",colour:new Color(.38f,.67f,.64f),mix:.58f),
                (id:"nova",title:"星野探索者",description:"盘发 · 象牙白飞行服",head:"HumanSpecies/HumanSpecies_02",body:"Starter/Starter_02",colour:new Color(.84f,.86f,.72f),mix:.82f),
                (id:"chief",title:"工坊老船长",description:"浓须 · 复古铜色护甲",head:"HumanSpecies/HumanSpecies_03",body:"Starter/Starter_01",colour:new Color(.69f,.47f,.27f),mix:.36f),
                (id:"maker",title:"浆果机械师",description:"卷发 · 浆果色飞行服",head:"HumanSpecies/HumanSpecies_04",body:"Starter/Starter_02",colour:new Color(.60f,.30f,.39f),mix:.74f),
                (id:"sentinel",title:"暮紫守望者",description:"长发 · 紫银色重装",head:"Starter/Starter_03",body:"Starter/Starter_03",colour:Color.white,mix:0f),
                (id:"fox",title:"白狐飞行员",description:"白狐面具 · 原色飞行服",head:"Starter/Starter_02",body:"Starter/Starter_02",colour:new Color(.38f,.67f,.64f),mix:0f)
            };
            var entries=new XRAvatarCatalog.Entry[presets.Length];
            for(int i=0;i<presets.Length;i++)
            {
                var p=presets[i];string source=vendor+p.body+"/"+Path.GetFileName(p.body)+".prefab",target=generated+"/"+p.id+"/"+p.id+".prefab";
                var prefab=BuildSidekickAvatar(source,vendor+p.head,generated+"/"+p.id,target,p.colour,p.mix);
                var contents=PrefabUtility.LoadPrefabContents(target);contents.GetComponent<XRTabletopAvatar>().appearanceId=p.id;PrefabUtility.SaveAsPrefabAsset(contents,target);PrefabUtility.UnloadPrefabContents(contents);
                string portrait=resources+"/"+p.id+".png";CaptureAvatarPortrait(prefab,portrait);
                AssetDatabase.ImportAsset(portrait,ImportAssetOptions.ForceSynchronousImport);var importer=(TextureImporter)AssetImporter.GetAtPath(portrait);importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.maxTextureSize=512;importer.textureCompression=TextureImporterCompression.Compressed;importer.SaveAndReimport();
                string thumbnail=resources+"/"+p.id+"-face.png";CaptureAvatarPortrait(prefab,thumbnail,true);AssetDatabase.ImportAsset(thumbnail,ImportAssetOptions.ForceSynchronousImport);var faceImporter=(TextureImporter)AssetImporter.GetAtPath(thumbnail);faceImporter.alphaIsTransparency=true;faceImporter.mipmapEnabled=false;faceImporter.maxTextureSize=256;faceImporter.textureCompression=TextureImporterCompression.Compressed;faceImporter.SaveAndReimport();
                entries[i]=new XRAvatarCatalog.Entry{id=p.id,title=p.title,description=p.description,prefab=prefab,portrait=AssetDatabase.LoadAssetAtPath<Texture2D>(portrait),thumbnail=AssetDatabase.LoadAssetAtPath<Texture2D>(thumbnail)};
                File.Copy(portrait,Path.Combine(AvatarSystemOutput,p.id+".png"),true);
            }
            const string catalogPath=resources+"/Catalog.asset";var catalog=AssetDatabase.LoadAssetAtPath<XRAvatarCatalog>(catalogPath);if(!catalog){catalog=ScriptableObject.CreateInstance<XRAvatarCatalog>();AssetDatabase.CreateAsset(catalog,catalogPath);}catalog.entries=entries;EditorUtility.SetDirty(catalog);
            var first=PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(entries[0].prefab));PrefabUtility.SaveAsPrefabAsset(first,"Assets/JunkyardRocketClub/Prefabs/Tabletop/XRTabletopAvatar.prefab");PrefabUtility.UnloadPrefabContents(first);AssetDatabase.SaveAssets();
        }
        static void CaptureAvatarPortrait(GameObject prefab,string path,bool close=false,bool shadowless=false,float arrival=1,bool headLabel=false)
        {
            var instance=UnityEngine.Object.Instantiate(prefab);var avatar=instance.GetComponent<XRTabletopAvatar>();var previousSun=RenderSettings.sun;
            var cameraObject=new GameObject("Avatar portrait camera");var camera=cameraObject.AddComponent<Camera>();camera.cullingMask=1<<31;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;camera.fieldOfView=33;camera.nearClipPlane=.01f;camera.farClipPlane=10;camera.stereoTargetEye=StereoTargetEyeMask.None;camera.GetUniversalAdditionalCameraData().allowXRRendering=false;
            var lightObject=new GameObject("Avatar portrait key");var key=lightObject.AddComponent<Light>();key.type=LightType.Directional;key.intensity=1.2f;key.cullingMask=1<<31;key.shadows=LightShadows.Soft;key.shadowStrength=.65f;key.shadowBias=.03f;key.shadowNormalBias=.1f;key.GetUniversalAdditionalLightData().usePipelineSettings=false;lightObject.transform.rotation=Quaternion.Euler(35,145,0);RenderSettings.sun=key;
            if(shadowless)key.shadows=LightShadows.None;
            int width=close?320:480,height=close?240:640;var texture=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32){antiAliasing=4};var previous=RenderTexture.active;
            try
            {
                foreach(var t in instance.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;instance.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                var pose=new XRTabletopPose{sequence=1,reference=1,headTracked=true,leftTracked=true,rightTracked=true,head=new Vector3(0,1.6f,0),left=new Vector3(-.24f,1.16f,.22f),right=new Vector3(.24f,1.16f,.22f)};
                avatar.Identity("",XRSharedArenaLayout.SeatColors[0]);avatar.Apply(pose);avatar.head.localPosition=pose.head;avatar.head.localRotation=Quaternion.identity;avatar.torso.rotation=Quaternion.identity;avatar.leftHand.localPosition=pose.left;avatar.rightHand.localPosition=pose.right;avatar.leftFingers.Render(1);avatar.rightFingers.Render(1);avatar.skeleton.Render(avatar);avatar.nameTag.gameObject.SetActive(false);
                if(arrival<1)foreach(var skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true)){var block=new MaterialPropertyBlock();skin.GetPropertyBlock(block);block.SetFloat("_SpawnProgress",arrival);block.SetFloat("_SpawnBaseY",avatar.head.position.y-.75f);block.SetFloat("_SpawnHeight",1.05f);skin.SetPropertyBlock(block);}
                camera.fieldOfView=36;cameraObject.transform.SetPositionAndRotation(new Vector3(0,1.44f,2.2f),Quaternion.LookRotation(new Vector3(0,-.14f,-2.2f)));
                if(close)
                {
                    var baked=new Mesh();var skin=avatar.skeleton.headSkin;skin.BakeMesh(baked);var points=baked.vertices.Select(v=>skin.transform.TransformPoint(v)).ToArray();var bounds=new Bounds(points[0],Vector3.zero);foreach(var point in points)bounds.Encapsulate(point);UnityEngine.Object.DestroyImmediate(baked);
                    float extent=Mathf.Max(.58f,Mathf.Max(bounds.size.y*1.25f,bounds.size.x*.95f)),distance=extent/(2*Mathf.Tan(18*Mathf.Deg2Rad));cameraObject.transform.SetPositionAndRotation(bounds.center+Vector3.forward*distance,Quaternion.Euler(0,180,0));
                }
                if(headLabel)
                {
                    if(ClubLocaleFonts.TMP)avatar.nameTag.font=ClubLocaleFonts.TMP;avatar.Identity("火箭搭子",XRSharedArenaLayout.SeatColors[0]);avatar.SetUserLabel("a1b2c3d4e5f647809abcdef0123456789",camera.transform);avatar.nameTag.gameObject.SetActive(true);avatar.nameTag.transform.position=avatar.head.position+Vector3.up*.29f;avatar.nameTag.transform.rotation=Quaternion.LookRotation(avatar.nameTag.transform.position-camera.transform.position,Vector3.up);avatar.nameTag.ForceMeshUpdate();
                    File.WriteAllText(Path.ChangeExtension(path,"txt"),avatar.nameTag.text+"\ncharacters="+avatar.nameTag.textInfo.characterCount+" mesh bounds="+avatar.nameTag.bounds+" visible="+avatar.nameTag.textInfo.characterInfo.Count(c=>c.isVisible));
                }
                camera.targetTexture=texture;camera.Render();RenderTexture.active=texture;
                var image=new Texture2D(width,height,TextureFormat.RGBA32,false);image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
                if(!close)
                {
                    var pixels=image.GetPixels32();int left=width,right=0,bottom=height,top=0;for(int y=0;y<height;y++)for(int x=0;x<width;x++)if(pixels[y*width+x].a>32){left=Mathf.Min(left,x);right=Mathf.Max(right,x);bottom=Mathf.Min(bottom,y);top=Mathf.Max(top,y);}
                    if(right>left&&top>bottom){left=Mathf.Max(0,left-18);bottom=Mathf.Max(0,bottom-18);right=Mathf.Min(width-1,right+18);top=Mathf.Min(height-1,top+18);var cropped=new Texture2D(right-left+1,top-bottom+1,TextureFormat.RGBA32,false);cropped.SetPixels(image.GetPixels(left,bottom,cropped.width,cropped.height));cropped.Apply();UnityEngine.Object.DestroyImmediate(image);image=cropped;}
                }
                File.WriteAllBytes(path,image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);
            }
            finally{RenderSettings.sun=previousSun;RenderTexture.active=previous;camera.targetTexture=null;texture.Release();UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(cameraObject);UnityEngine.Object.DestroyImmediate(lightObject);UnityEngine.Object.DestroyImmediate(instance);}
        }
    }
}
#endif
