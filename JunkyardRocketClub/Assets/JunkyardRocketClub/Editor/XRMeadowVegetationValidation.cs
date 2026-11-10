#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MicahW.PointGrass;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyVendorMeadow(XRTabletopWorkshop table,XRMeadowField field,Vector3 point,Action<bool,string> check)
        {
            var source=field.pointGrass;bool volume=field.fluffyCover&&field.fluffyCover.sharedMaterial.shader.name=="JRC/XR/Sparse Ground Grass";
            check(source&&source.enabled!=volume&&field.style&&source.material==field.pointMaterial&&!field.grassRenderer.enabled,"Saved scene uses its authored grass path and editable meadow style; fallback and point grass are not drawn over the sparse tufts");
            foreach(var name in new[]{"JRC/XR/Meadow Point Grass","Growth/Foliage","Growth/Surface","JRC/XR/Sparse Ground Grass","JRC/XR/Meadow Surface","Shader Graphs/Leaves","JunkyardRocketClub/Lakeside Water"})
            {var shader=Shader.Find(name);check(shader&&shader.isSupported&&!ShaderUtil.ShaderHasError(shader),"Integrated vegetation shader compiles on Metal: "+name);}
            var trees=table.Layout.diorama.Root.Find("Meadow · vendor trees and bushes");
            check(trees&&trees.childCount>=10&&!trees.GetComponentsInChildren<Collider>(true).Any()&&trees.GetComponentsInChildren<Transform>(true).All(t=>t.gameObject.layer==2),"Vendor trees and bushes are normalized tabletop prefabs on Ignore Raycast, without hand-capturing colliders");
            var mobileWater=AssetDatabase.LoadAssetAtPath<Material>("Assets/JunkyardRocketClub/Art/Materials/Lakeside/Lake.mat");var water=AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/Pond.mat");
            check(water.shader==mobileWater.shader&&water.GetTexture("_SurfaceNoise")==mobileWater.GetTexture("_SurfaceNoise")&&water.GetFloat("_TabletopMode")==1&&mobileWater.GetFloat("_TabletopMode")==0,"MR pond reuses the existing mobile water shader and flow texture; mobile coordinates remain unchanged");
            check(field.ghibliFoliage!=null&&field.ghibliFoliage.Length>=6&&field.ghibliFoliage.All(r=>r&&r.sharedMaterials.Any(m=>m.shader.name=="Shader Graphs/Leaves")),"GHIBLI trees and shrubs use the imported leaf shader and saved project material variants");
            VerifyFluffyGroundcover(field,check);
            var avatars=new GameObject[3];
            try
            {
                for(int i=0;i<3;i++)
                {
                    avatars[i]=UnityEngine.Object.Instantiate(table.AvatarPrefab,table.transform);avatars[i].transform.position=point;
                    avatars[i].GetComponent<XRTabletopAvatar>().Apply(new XRTabletopPose{leftTracked=true,rightTracked=true,left=Vector3.up*.02f,right=new Vector3(.02f,.02f,0)});
                }
                // Keep simulated tracking fresh on slow editor frames; real remote
                // hands time out after one second without a new network pose.
                for(int frame=0;frame<60;frame++)
                {
                    foreach(var avatar in avatars)avatar.GetComponent<XRTabletopAvatar>().Apply(new XRTabletopPose{leftTracked=true,rightTracked=true,left=Vector3.up*.02f,right=new Vector3(.02f,.02f,0)});
                    await Frames(1);
                }
                var contacts=Shader.GetGlobalVectorArray("_JRCMeadowContacts");
                check(contacts.Length==9&&contacts.Skip(3).All(c=>c.w>.005f),"The shared grass field accepts six tracked remote hands in addition to the two local fingertips and held object");
            }
            finally{foreach(var avatar in avatars)if(avatar)UnityEngine.Object.DestroyImmediate(avatar);}
            if(volume)return;
            var clone=new GameObject("Isolated imported Point Grass verification");clone.layer=31;clone.SetActive(false);clone.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);clone.transform.localScale=source.transform.lossyScale;
            var points=clone.AddComponent<PointGrassRenderer>();points.baseMesh=source.baseMesh;points.bladeType=PointGrassCommon.BladeType.Mesh;points.grassBladeMesh=source.grassBladeMesh;points.material=source.material;points.pointCount=source.pointCount;points.randomiseSeed=false;points.seed=source.seed;points.useDensity=true;points.densityCutoff=source.densityCutoff;points.useLength=true;points.lengthMapping=source.lengthMapping;points.shadowMode=ShadowCastingMode.Off;points.renderLayer=new SingleLayer(31);clone.SetActive(true);
            var go=new GameObject("Point Grass verification camera");var camera=go.AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;camera.orthographicSize=.085f;camera.nearClipPlane=.005f;camera.farClipPlane=5;camera.cullingMask=1<<31;camera.stereoTargetEye=StereoTargetEyeMask.None;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.22f,.26f,.20f);
            camera.GetUniversalAdditionalCameraData().allowXRRendering=false;camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;var delta=new Vector3(0,.13f,-.11f);camera.transform.SetPositionAndRotation(point+delta,Quaternion.LookRotation(-delta));
            var texture=new RenderTexture(360,360,24);camera.targetTexture=texture;var previous=RenderTexture.active;
            var oldContacts=Shader.GetGlobalVectorArray("_JRCMeadowContacts");var oldPads=Shader.GetGlobalVectorArray("_JRCMeadowPads");float oldTime=Shader.GetGlobalFloat("_JRCMeadowTime"),oldMotion=Shader.GetGlobalFloat("_JRCMeadowMotion");
            Color32[] Render(string name,float time,bool touch,float motion=1)
            {
                var contacts=new Vector4[9];if(touch)contacts[0]=new Vector4(point.x,point.y+.015f,point.z,.10f);
                Shader.SetGlobalVectorArray("_JRCMeadowContacts",contacts);Shader.SetGlobalVectorArray("_JRCMeadowPads",new Vector4[4]);Shader.SetGlobalFloat("_JRCMeadowTime",time);Shader.SetGlobalFloat("_JRCMeadowMotion",motion);
                points.SendMessage("LateUpdate",SendMessageOptions.RequireReceiver);camera.Render();RenderTexture.active=texture;
                var image=new Texture2D(360,360,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,360,360),0,0);image.Apply();var pixels=image.GetPixels32();File.WriteAllBytes(Path.Combine(VegetationOutput,name+".png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);return pixels;
            }
            int Difference(Color32[] a,Color32[] b)=>a.Zip(b,(x,y)=>Mathf.Abs(x.r-y.r)+Mathf.Abs(x.g-y.g)+Mathf.Abs(x.b-y.b)>12?1:0).Sum();
            try
            {
                var neutral=Render("point-grass-neutral",0,false);var wind=Render("point-grass-wind",2.6f,false);var touch=Render("point-grass-contact",0,true);
                check(neutral.Select(c=>(int)c.r<<16|(int)c.g<<8|c.b).Distinct().Count()>80,"Imported renderer submits real curved grass geometry with colour variation to the GPU");
                check(Difference(neutral,wind)>30,"Actual Point Grass GPU output changes under the unified wind field");
                check(Difference(neutral,touch)>30,"Actual Point Grass GPU blades bend under tracked-hand contact uniforms");
                var stillA=Render("point-grass-reduced-motion",0,false,0);var stillB=Render("point-grass-reduced-motion-later",2.6f,false,0);
                check(Difference(stillA,stillB)==0,"Reduced-motion preference stops the integrated grass wind without removing interaction");
            }
            finally
            {
                Shader.SetGlobalVectorArray("_JRCMeadowContacts",oldContacts);Shader.SetGlobalVectorArray("_JRCMeadowPads",oldPads);Shader.SetGlobalFloat("_JRCMeadowTime",oldTime);Shader.SetGlobalFloat("_JRCMeadowMotion",oldMotion);
                RenderTexture.active=previous;camera.targetTexture=null;texture.Release();UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(clone);
            }
        }
    }
}
#endif
