#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Hands;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyStartupCoach(XRPalmSceneEntrance gate,WorkshopRig rig,PalmFixture fixture,string output,Action<bool,string> check)
        {
            var coach=gate.StartupGuide;var camera=rig.view;var views=new List<XRUIFieldOfView.View>();
            check(coach&&coach.Visible&&coach.State==XRStartupGuide.Phase.Waiting&&coach.Caption=="双手同时贴桌，保持 3 秒","The simultaneous placement instruction is visible without any tracked hand");
            check(!coach.GetComponentsInChildren<Collider>(true).Any()&&!coach.GetComponentsInChildren<UnityEngine.UI.Button>(true).Any()&&coach.GetComponentsInChildren<TMPro.TMP_Text>().Length==2,"The startup coach contains only a title, one instruction and noninteractive graphics");
            bool hadH=EditorPrefs.HasKey("JRC.XR.FOVPreview.H"),hadV=EditorPrefs.HasKey("JRC.XR.FOVPreview.V");float oldH=EditorPrefs.GetFloat("JRC.XR.FOVPreview.H",90),oldV=EditorPrefs.GetFloat("JRC.XR.FOVPreview.V",70);var oldOptical=XRDisplayPolicy.OpticalSeeThroughOverride;
            var pose=new Pose(camera.transform.position,camera.transform.rotation);
            var clear=camera.clearFlags;var background=camera.backgroundColor;
            try
            {
                XRDisplayPolicy.OpticalSeeThroughOverride=true;
                camera.transform.rotation=Quaternion.Euler(pose.rotation.eulerAngles.x,pose.rotation.eulerAngles.y,0);
                EditorPrefs.SetFloat("JRC.XR.FOVPreview.H",40);
                foreach(float vertical in new[]{14f,18f,24f})
                {
                    EditorPrefs.SetFloat("JRC.XR.FOVPreview.V",vertical);await Frames(4);
                    XRUIFieldOfView.TryRead(camera,views,out _);
                    var corners=new List<Vector3>();for(int i=0;i<4;i++)corners.Add(coach.transform.TransformPoint(new Vector3(((i&1)==0?-1:1)*coach.FrameSize.x*.5f,((i&2)==0?-1:1)*coach.FrameSize.y*.5f,0)));
                    check(coach.FitInside&&InMenuViews(corners,views),"The complete startup frame fits the safe viewport at simulated vertical FOV "+vertical);
                    if(vertical==14)
                    {
                        File.WriteAllText(Path.Combine(output,"no-hands-renderers.txt"),"state="+coach.State+" caption="+coach.Caption+"\n"+string.Join("\n",coach.GetComponentsInChildren<Renderer>(true).Select(r=>r.name+" active="+r.gameObject.activeInHierarchy+" enabled="+r.enabled+" position="+r.transform.position+" bounds="+r.bounds)));
                        CaptureStartup(camera,views[0],Path.Combine(output,"01-no-hands-rokid-narrow.png"));
                        ScreenCapture.CaptureScreenshot(Path.Combine(output,"00-game-view-no-hands.png"));await Frames(4);
                    }
                }
                camera.transform.rotation=Quaternion.Euler(18,95,15);await Frames(5);XRUIFieldOfView.TryRead(camera,views,out _);
                check(coach.Visible&&Mathf.Abs(Mathf.DeltaAngle(coach.transform.eulerAngles.z,0))<.01f,"The short startup coach remains visible after head movement and keeps world roll zero");
                var palette=XRDisplayPolicy.Palette(null);
                check(palette&&palette.opticalSeeThrough&&coach.GetComponentsInChildren<LineRenderer>().All(l=>l.sharedMaterial&&l.sharedMaterial.color.maxColorComponent>.5f)&&!coach.GetComponentsInChildren<Renderer>().Any(r=>r is MeshRenderer&&r.GetComponent<TMPro.TMP_Text>()==null&&r.GetComponent<TMPro.TMP_SubMesh>()==null),"OST startup uses bright unlit palette strokes and text without an opaque background mesh");
                camera.clearFlags=CameraClearFlags.Skybox;camera.backgroundColor=Color.gray;gate.Loading("正在准备桌面场景…");
                check(coach.Visible&&coach.State==XRStartupGuide.Phase.Loading&&coach.Caption=="正在准备桌面场景…","Loading uses the same visible coach and a single status line");
                check(camera.clearFlags==CameraClearFlags.SolidColor&&camera.backgroundColor==Color.clear,"Loading preserves a transparent OST view even after core initialization configures a skybox");
                CaptureStartup(camera,views[0],Path.Combine(output,"02-loading.png"));
                // Update restores the waiting state until placement really confirms.
                fixture.sample=new XRPalmPlacementSample{hand=Handedness.Left,position=camera.transform.position+new Vector3(0,-.5f,.4f),normal=Vector3.right,head=camera.transform.position,open=true};fixture.tracked=true;await Frames(5);
                check(coach.Visible&&coach.State==XRStartupGuide.Phase.Adjusting&&coach.Caption=="双手掌心朝下，贴平桌面"&&gate.Hold.Elapsed==0,"Tilted palms show how to correct placement and block progress");
                fixture.sample.normal=Vector3.up;await Until(()=>gate.Hold.Elapsed>.25f,"A valid palm did not start the original hold",4);
                check(coach.Visible&&coach.State==XRStartupGuide.Phase.Holding&&coach.Caption=="双手保持静止","The hold instruction appears during the original continuous palm hold");
                fixture.tracked=false;await Frames(5);
                check(coach.Visible&&coach.State==XRStartupGuide.Phase.Waiting&&gate.Hold.Elapsed==0,"Losing a hand resets the hold but never blanks the startup instruction");
                fixture.focused=false;await Frames(3);check(coach.Visible&&!gate.Placed,"Missing hand-tracking focus cannot confirm placement or hide the coach");fixture.focused=true;
            }
            finally
            {
                fixture.tracked=false;fixture.focused=true;camera.transform.SetPositionAndRotation(pose.position,pose.rotation);camera.clearFlags=clear;camera.backgroundColor=background;XRDisplayPolicy.OpticalSeeThroughOverride=oldOptical;
                if(hadH)EditorPrefs.SetFloat("JRC.XR.FOVPreview.H",oldH);else EditorPrefs.DeleteKey("JRC.XR.FOVPreview.H");if(hadV)EditorPrefs.SetFloat("JRC.XR.FOVPreview.V",oldV);else EditorPrefs.DeleteKey("JRC.XR.FOVPreview.V");
            }
        }
        static void CaptureStartup(Camera source,XRUIFieldOfView.View eye,string path)
        {
            var go=new GameObject("Startup review camera");var camera=go.AddComponent<Camera>();camera.CopyFrom(source);camera.stereoTargetEye=StereoTargetEyeMask.None;camera.enabled=false;camera.useOcclusionCulling=false;
            camera.GetUniversalAdditionalCameraData().allowXRRendering=false;camera.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
            int width=1536,height=Mathf.RoundToInt(width*eye.projection.m00/eye.projection.m11);var texture=new RenderTexture(width,height,24){antiAliasing=4};var active=RenderTexture.active;
            try
            {
                camera.projectionMatrix=eye.projection;camera.worldToCameraMatrix=eye.view;RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=texture});RenderTexture.active=texture;
                var image=new Texture2D(width,height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);
            }
            finally{RenderTexture.active=active;camera.targetTexture=null;texture.Release();UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}
#endif
