#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Hands;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string HandReferenceArmed="JRC.XR.HandReferenceValidation";
        static readonly string HandReferenceOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRMaterialSpatial/UnityHandReference"));
        [InitializeOnLoadMethod]static void RegisterHandReferenceValidation()
        {
            EditorApplication.playModeStateChanged+=state=>
            {if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(HandReferenceArmed,false)){SessionState.SetBool(HandReferenceArmed,false);EditorApplication.delayCall+=RunHandReferenceValidation;}};
        }
        static void ValidateHandReference(string id)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before checking the hand rendering.");
            SessionState.SetString(HandReferenceArmed+".id",id);SessionState.SetBool(HandReferenceArmed,true);SessionState.SetBool("JRC.XR.PalmFixtureNext",true);SessionState.SetBool("JRC.XR.SimulateNext",false);busy=true;EditorApplication.isPlaying=true;
        }
        static async void RunHandReferenceValidation()
        {
            Directory.CreateDirectory(HandReferenceOutput);Directory.CreateDirectory(MobileOutput);var report=new CameraReport();
            void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);report.checks.Add(message);}
            Application.LogCallback log=(message,stack,type)=>{if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)report.errors.Add(message);};Application.logMessageReceived+=log;
            try
            {
                await Until(()=>UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.rig?.NativePresentation?.Contours.Count>=2,"Native hand meshes did not initialize",18);await Frames(12);
                var session=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();var policy=session.rig.NativePresentation;
                File.WriteAllText(Path.Combine(HandReferenceOutput,"native-bindings.txt"),string.Join("\n",policy.Contours.Select(c=>ParentPath(c.Source.transform)+" halo="+(bool)c.Halo+" fade="+c.WristFadeAvailable+" bones="+string.Join(",",((SkinnedMeshRenderer)c.Source).bones.Select(b=>b?b.name:"null")))));
                Check(Mathf.Approximately(policy.OutlineMaterial.GetFloat("_OutlinePixels"),1.05f)&&policy.HaloMaterial.GetFloat("_OutlinePixels")<3,"Reference style uses a fine 1.05-pixel white core and a restrained outer halo");
                Check(policy.Contours.All(c=>c.Halo&&c.WristFadeAvailable),"Both official native hand variants bind their halo and tracked wrist/palm fade");
                Check(policy.Contours.All(c=>((SkinnedMeshRenderer)c.Contour).sharedMesh==((SkinnedMeshRenderer)c.Source).sharedMesh),"The native hand mesh and skeleton remain shared; no CPU mesh copy or modified sample asset is needed");
                var visuals=Resources.Load<XRHandVisualMeshes>("XRHandVisuals/HandVisualMeshes");
                Check(visuals&&visuals.entries.Length==4&&policy.Contours.All(c=>visuals.Resolve(c.OriginalMesh)==((SkinnedMeshRenderer)c.Source).sharedMesh),"Both hands and native device variants use the baked smooth display mesh without changing their rig");
                Check(visuals.entries.All(e=>e.visual.vertexCount<20000&&e.visual.indexFormat==UnityEngine.Rendering.IndexFormat.UInt16&&e.visual.bindposes.SequenceEqual(e.source.bindposes)),"Display meshes retain native bind poses and fit the 16-bit mobile vertex budget");
                Check(visuals.entries.All(e=>e.visual.boneWeights.All(w=>Mathf.Abs(w.weight0+w.weight1+w.weight2+w.weight3-1)<.0001f&&w.boneIndex0<e.source.bindposes.Length&&w.boneIndex1<e.source.bindposes.Length&&w.boneIndex2<e.source.bindposes.Length&&w.boneIndex3<e.source.bindposes.Length)),"Smoothed skin weights remain normalized and reference only native bones");
                File.WriteAllText(Path.Combine(HandReferenceOutput,"mesh-budget.txt"),string.Join("\n",visuals.entries.Select(e=>e.source.name+": "+e.source.vertexCount+" -> "+e.visual.vertexCount+" visual vertices; bones="+e.visual.bindposes.Length)));
                await VerifyHandPresentation(session,Check);
                CaptureReferenceHands(session,Check);
                Check(report.errors.Count==0,"No runtime errors in hand styling, tracking loss, focus changes and near-only policy");report.passed=true;
            }
            catch(Exception e){report.failure=e.ToString();}
            finally
            {
                Application.logMessageReceived-=log;File.WriteAllText(Path.Combine(HandReferenceOutput,"acceptance.json"),JsonUtility.ToJson(report,true));
                busy=false;Write(new Job{id=SessionState.GetString(HandReferenceArmed+".id","hand-style"),command="validate-hand-style"},report.passed,report.failure??string.Join("\n",report.checks));EditorApplication.isPlaying=false;
            }
        }
        static void CaptureReferenceHands(WorkshopSession session,Action<bool,string> check)
        {
            var policy=session.rig.NativePresentation;
            var left=session.rig.NativeOrigin.GetComponentsInChildren<XRHandMeshController>(true).First(c=>c.handTrackingEvents&&c.handTrackingEvents.handedness==Handedness.Left&&c.handMeshRenderer);
            var hand=policy.Contours.First(c=>c.Source==left.handMeshRenderer);
            var source=(SkinnedMeshRenderer)hand.Source;var mesh=new Mesh();source.BakeMesh(mesh);
            var originalMesh=new Mesh();var display=source.sharedMesh;
            try{source.sharedMesh=hand.OriginalMesh;source.BakeMesh(originalMesh);}finally{source.sharedMesh=display;}
            var go=new GameObject("Native hand reference render",typeof(MeshFilter),typeof(MeshRenderer));go.layer=30;go.GetComponent<MeshFilter>().sharedMesh=mesh;
            go.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);go.transform.localScale=source.transform.lossyScale;
            var renderer=go.GetComponent<MeshRenderer>();var solid=new Material(Shader.Find("Universal Render Pipeline/Unlit"));solid.SetColor("_BaseColor",Color.white);renderer.sharedMaterial=solid;
            var cameraObject=new GameObject("Hand reference evidence camera");var camera=cameraObject.AddComponent<Camera>();camera.enabled=false;camera.cullingMask=1<<30;camera.stereoTargetEye=StereoTargetEyeMask.None;camera.clearFlags=CameraClearFlags.SolidColor;camera.nearClipPlane=.001f;camera.farClipPlane=10;camera.orthographic=true;camera.orthographicSize=Mathf.Max(.06f,renderer.bounds.extents.magnitude*1.15f);
            var bones=source.bones;
            var wrist=bones.First(b=>b&&b.name.EndsWith("_Wrist"));var index=bones.First(b=>b&&b.name.EndsWith("_IndexProximal"));var little=bones.First(b=>b&&b.name.EndsWith("_LittleProximal"));var middle=bones.First(b=>b&&b.name.EndsWith("_MiddleProximal"));
            var up=(middle.position-wrist.position).normalized;var direction=Vector3.Cross(index.position-wrist.position,little.position-wrist.position).normalized;
            camera.transform.SetPositionAndRotation(renderer.bounds.center+direction,Quaternion.LookRotation(-direction,up));
            // Frame the real palm plane rather than the model's import axes,
            // which can make an open hand look like a fist when seen end-on.
            float extent=0;foreach(var vertex in mesh.vertices){var offset=go.transform.TransformPoint(vertex)-renderer.bounds.center;extent=Mathf.Max(extent,Mathf.Abs(Vector3.Dot(offset,camera.transform.up)),Mathf.Abs(Vector3.Dot(offset,camera.transform.right)));}camera.orthographicSize=Mathf.Max(.04f,extent*1.12f);
            var data=camera.GetUniversalAdditionalCameraData();data.allowXRRendering=false;data.renderPostProcessing=false;
            var old=new Material(policy.OutlineMaterial);old.SetFloat("_OutlinePixels",1.25f);old.SetColor("_OutlineColor",Color.white);
            try
            {
                Color32[] Render(string name,Color background)
                {
                    camera.backgroundColor=background;var pixels=CaptureHand(camera,"hand-reference-temp");
                    File.Copy(Path.Combine(MobileOutput,"hand-reference-temp.png"),Path.Combine(HandReferenceOutput,name+".png"),true);File.Delete(Path.Combine(MobileOutput,"hand-reference-temp.png"));return pixels;
                }
                var dark=new Color(.025f,.04f,.055f);var cyan=new Color(.015f,.65f,.88f);
                var solidPixels=Render("00-native-silhouette",dark);
                go.GetComponent<MeshFilter>().sharedMesh=originalMesh;
                var style=go.AddComponent<XRHandContourVisual>();style.Setup(renderer,source.sharedMaterial,old);renderer.enabled=true;style.ApplyVisibility(true);
                Render("01-before",dark);
                // Rendering a baked pose isolates the real hand topology while
                // retaining the same world-space fade as its live native rig.
                style.Contour.gameObject.SetActive(false);UnityEngine.Object.DestroyImmediate(style);renderer.sharedMaterial=solid;go.GetComponent<MeshFilter>().sharedMesh=mesh;
                style=go.AddComponent<XRHandContourVisual>();style.Setup(renderer,source.sharedMaterial,policy.OutlineMaterial,policy.HaloMaterial);style.ApplyVisibility(true);
                var block=new MaterialPropertyBlock();hand.Contour.GetPropertyBlock(block);style.Contour.SetPropertyBlock(block);style.Halo.SetPropertyBlock(block);
                var after=Render("02-after-dark",dark);Render("03-after-cyan",cyan);
                int interior=0,filled=0,lit=0;
                bool White(Color32 c)=>c.r>160&&c.g>160&&c.b>160;
                for(int y=5;y<1019;y++)for(int x=5;x<1019;x++)
                {int i=y*1024+x;if(White(after[i]))lit++;if(White(solidPixels[i])&&White(solidPixels[i-4])&&White(solidPixels[i+4])&&White(solidPixels[i-4096])&&White(solidPixels[i+4096])){interior++;if(White(after[i]))filled++;}}
                check(lit>100&&interior>1000&&filled<interior*.01f,"Actual native hand renders a white edge while the palm interior stays transparent");
                check(block.GetVector("_WristFade").z>.99f,"The reference capture uses the live tracked wrist fade, with no artificial solid cuff");
                File.WriteAllText(Path.Combine(HandReferenceOutput,"render-metrics.json"),JsonUtility.ToJson(new HandReferencePixels{whitePixels=lit,interiorSamples=interior,interiorFilled=filled,postProcessing=false},true));
            }
            finally{UnityEngine.Object.Destroy(go);UnityEngine.Object.Destroy(cameraObject);UnityEngine.Object.Destroy(mesh);UnityEngine.Object.Destroy(originalMesh);UnityEngine.Object.Destroy(solid);UnityEngine.Object.Destroy(old);}
        }
        [Serializable]sealed class HandReferencePixels{public int whitePixels,interiorSamples,interiorFilled;public bool postProcessing;}
    }
}
#endif
