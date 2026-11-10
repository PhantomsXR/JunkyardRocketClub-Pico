#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string SpatialValidation="JRC.XR.SpatialGlassValidation";
        static readonly string SpatialOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/MRSpatialUIV1/UnityValidation"));

        [MenuItem("Junkyard Rocket Club/XR Hologram/Validate spatial glass UI (no build)")]
        public static void ValidateSpatialGlassMenu()=>ValidateSpatialGlass("menu");
        static void ValidateSpatialGlass(string id)
        {SessionState.SetBool(SpatialValidation,true);ValidateDedicatedUI(id);}

        static void CaptureDedicatedUI(WorkshopSession session,string name,string outputOverride=null,int width=1800,int height=1300)
        {
            if(!SessionState.GetBool(SpatialValidation,false)&&outputOverride==null){CaptureMobile(session,name);return;}
            string output=outputOverride??SpatialOutput;Directory.CreateDirectory(output);
            var ui=session.Tabletop.Workspace.UI;
            var go=new GameObject("Spatial UI validation camera");var camera=go.AddComponent<Camera>();camera.CopyFrom(session.rig.view);
            camera.stereoTargetEye=StereoTargetEyeMask.None;camera.enabled=false;camera.fieldOfView=48;
            if(SessionState.GetBool(RadialValidation,false))camera.fieldOfView=54;
            camera.GetUniversalAdditionalCameraData().allowXRRendering=false;camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            var anchor=session.Tabletop.Layout.playSpaceAnchor;
            camera.transform.SetPositionAndRotation(anchor.TransformPoint(new Vector3(0,.67f,-1.05f)),anchor.rotation*Quaternion.LookRotation(new Vector3(0,-.50f,.95f)));
            var texture=new RenderTexture(width,height,24);var previous=RenderTexture.active;camera.targetTexture=texture;
            var renderers=session.rig.NativeOrigin.GetComponentsInChildren<Renderer>(true);var hidden=renderers.Select(r=>r.forceRenderingOff).ToArray();foreach(var r in renderers)r.forceRenderingOff=true;
            try
            {
                foreach(var points in session.Tabletop.Layout.diorama.Root.GetComponentsInChildren<MicahW.PointGrass.PointGrassRenderer>())if(points.enabled)points.SendMessage("LateUpdate");
                camera.Render();RenderTexture.active=texture;var image=new Texture2D(texture.width,texture.height,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);image.Apply();
                File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());UnityEngine.Object.Destroy(image);
            }
            finally{for(int i=0;i<renderers.Length;i++)if(renderers[i])renderers[i].forceRenderingOff=hidden[i];RenderTexture.active=previous;camera.targetTexture=null;texture.Release();UnityEngine.Object.Destroy(texture);UnityEngine.Object.Destroy(go);}
        }

        static void CheckSpatialSkin(WorkshopSession session,Action<bool,string> check)
        {
            if(!SessionState.GetBool(SpatialValidation,false))return;
            var ui=session.Tabletop.Workspace.UI;var surfaces=ui.Surface.GetComponentsInChildren<XRSpatialUISurface>(true);
            check(surfaces.Length>8&&surfaces.All(s=>s.material.shader.name=="JRC/XR/Spatial UI Glass"&&s.material.shader.isSupported),"Spatial surfaces use the supported shared glass shader");
            check(surfaces.Select(s=>s.material).Distinct().Count()==1,"Glass controls share one material; no camera blur or per-button material instances");
            check(!ui.Surface.GetComponentsInChildren<Outline>(true).Any(),"The old outlined gold control treatment is absent");
            check((ui.Surface.additionalShaderChannels&AdditionalCanvasShaderChannels.TexCoord2)!=0,"Native Canvas includes glass interaction vertex data");
            check(SameRGB(ui.Buttons["primary"].GetComponent<Image>().color,ui.ActivePalette.Resolve(XRUIColorRole.Action,session.progress.data.uiHighContrast,session.progress.data.uiReduceTransparency)),"Primary action uses the active palette action color");
            check(ui.Buttons["settings-open"].GetComponentInParent<RectTransform>().IsChildOf(ui.Surface.transform),"Utility dock remains on the existing anchored surface");
        }
    }
}
#endif
