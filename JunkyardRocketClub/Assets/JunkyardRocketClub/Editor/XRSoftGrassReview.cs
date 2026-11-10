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
        static readonly string SoftGrassOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRSoftGrass"));
        static void ReviewSoftGrass(bool apply)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before editing grass assets.");
            var field=UnityEngine.Object.FindAnyObjectByType<XRMeadowField>();
            if(!field||!field.fluffyCover)throw new InvalidOperationException("Open the authored XR assembly scene first.");
            Directory.CreateDirectory(SoftGrassOutput);
            if(apply)ApplySoftGrassAssets(field);
            float previousTime=field.previewTime;field.previewTime=0;field.RefreshPreview();
            try
            {
                var root=field.fluffyCover.transform.parent;
                CaptureSoftGrass(field,root,new Vector3(0,.035f,0),new Vector3(.60f,1.10f,-1.35f),apply?"after-overview":"before-overview");
                CaptureSoftGrass(field,root,new Vector3(-.43f,.031f,-.07f),new Vector3(.10f,.20f,-.22f),apply?"after-detail":"before-detail");
                CaptureSoftGrass(field,root,new Vector3(-.43f,.031f,-.07f),new Vector3(.04f,.065f,-.23f),apply?"after-low-angle":"before-low-angle");
            }
            finally{field.previewTime=previousTime;field.RefreshPreview();}
        }
        static void ApplySoftGrassAssets(XRMeadowField field)
        {
            var layout=field.GetComponent<XRAssemblySceneLayout>();var root=layout.diorama.Root;
            var cedar=root.GetComponentsInChildren<MeshRenderer>().First(r=>r.name=="Park · Cedar");
            var bounds=cedar.localBounds;var clubhouse=new Bounds();bool first=true;
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
            {
                var p=root.InverseTransformPoint(cedar.transform.TransformPoint(bounds.center+Vector3.Scale(bounds.extents,new Vector3(x,y,z))));
                if(first){clubhouse=new Bounds(p,Vector3.zero);first=false;}else clubhouse.Encapsulate(p);
            }
            clubhouse.Expand(new Vector3(.035f,1,.035f));
            ConfigureFluffyCover(layout,clubhouse,field.style);
            var lighting=AssetDatabase.LoadAssetAtPath<XRTabletopLightingProfile>(ParkFolder+"/Lighting/MeadowDaylight.asset");
            float shadow=lighting?lighting.grassShadowInfluence:.58f;
            var groundTexture=PrepareMeadowGroundTexture();
            foreach(var name in new[]{"Meadow","MeadowFeather"})
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/"+name+".mat");
                material.SetTexture("_GroundMap",groundTexture);material.SetFloat("_GroundTiling",4);material.SetFloat("_GroundDetail",.4f);
                material.SetColor("_BaseColor",field.style.ground);material.SetColor("_LightColor",Color.Lerp(field.style.ground,field.style.tip,.30f));
                if(material.HasProperty("_ShadowFactor"))material.SetFloat("_ShadowFactor",shadow);
                EditorUtility.SetDirty(material);AssetDatabase.SaveAssetIfDirty(material);
            }
            foreach(var path in new[]{ParkFolder+"/Materials/InteractiveMeadow.mat",VegetationFolder+"/MeadowPointGrass.mat"})
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                material.SetFloat("_WindStrength",field.style.grassWind);
                if(material.HasProperty("_BladeHeight"))material.SetVector("_BladeHeight",new Vector4(field.style.bladeHeight.x,field.style.bladeHeight.y,0,0));
                EditorUtility.SetDirty(material);AssetDatabase.SaveAssetIfDirty(material);
            }
            AssetDatabase.SaveAssetIfDirty(field.fluffyCover.sharedMaterial);
            AssetDatabase.SaveAssetIfDirty(field.fluffyCover.GetComponent<MeshFilter>().sharedMesh);
            foreach(var name in new[]{"JRC/XR/Sparse Ground Grass","JRC/XR/Meadow Surface"})
            {
                var shader=Shader.Find(name);
                if(!shader||!shader.isSupported||ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("Grass shader failed: "+name);
            }
            field.RefreshPreview();
            var checks=new System.Collections.Generic.List<string>();
            checks.Add("PASS Textured ground and sparse grass shaders compile on "+SystemInfo.graphicsDeviceType);
            VerifyFluffyGroundcover(field,(passed,message)=>{checks.Add((passed?"PASS ":"FAIL ")+message);});
            File.WriteAllLines(Path.Combine(SoftGrassOutput,"validation.txt"),checks);
            if(checks.Any(c=>c.StartsWith("FAIL ")))throw new InvalidOperationException("Grass GPU validation failed; see "+SoftGrassOutput);
        }
        static void CaptureSoftGrass(XRMeadowField field,Transform root,Vector3 target,Vector3 delta,string name,string outputDirectory=null)
        {
            var go=new GameObject("Temporary soft grass review");var camera=go.AddComponent<Camera>();
            camera.enabled=false;camera.nearClipPlane=.002f;camera.farClipPlane=30;camera.fieldOfView=40;
            camera.clearFlags=CameraClearFlags.Skybox;
            var data=camera.GetUniversalAdditionalCameraData();data.allowXRRendering=false;data.renderPostProcessing=false;
            var point=root.TransformPoint(target);var offset=root.TransformVector(delta);
            camera.transform.SetPositionAndRotation(point+offset,Quaternion.LookRotation(-offset,root.up));
            var texture=new RenderTexture(1400,1000,24){antiAliasing=4};var previous=RenderTexture.active;camera.targetTexture=texture;
            try
            {
                if(field.pointGrass&&field.pointGrass.isActiveAndEnabled)field.pointGrass.SendMessage("LateUpdate");
                camera.Render();RenderTexture.active=texture;
                var image=new Texture2D(texture.width,texture.height,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);image.Apply();
                File.WriteAllBytes(Path.Combine(outputDirectory??SoftGrassOutput,name+".png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);
            }
            finally{RenderTexture.active=previous;camera.targetTexture=null;texture.Release();UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}
#endif
