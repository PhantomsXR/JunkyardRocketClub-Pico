#if UNITY_EDITOR
using System;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string ParkMotionArmed="JRC.XR.ParkMotionCapture";
        [InitializeOnLoadMethod]static void RegisterParkMotion()
        {EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(ParkMotionArmed,false)){SessionState.SetBool(ParkMotionArmed,false);EditorApplication.delayCall+=CaptureParkMotion;}};}
        static void StartParkMotion(string id)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before the isolated motion capture.");
            if(!StartFreePlay(true))return;SessionState.SetString(ParkMotionArmed+".id",id);SessionState.SetBool(ParkMotionArmed,true);SessionState.SetBool("JRC.XR.PalmFixtureNext",true);busy=true;
        }
        static async void CaptureParkMotion()
        {
            Camera camera=null;RenderTexture texture=null;Texture2D image=null;var previous=RenderTexture.active;
            try
            {
                await Until(()=>UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.Tabletop?.Spatial!=null,"Motion capture scene did not initialize after the palm fixture",25);await Frames(20);
                var table=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>().Tabletop;var go=new GameObject("Temporary environment motion camera");camera=go.AddComponent<Camera>();camera.CopyFrom(table.Session.rig.view);camera.enabled=false;camera.stereoTargetEye=StereoTargetEyeMask.None;camera.fieldOfView=45;camera.GetUniversalAdditionalCameraData().allowXRRendering=false;camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
                var point=table.Diorama.Root.TransformPoint(new Vector3(0,.07f,0));var arena=table.Layout.GetComponent<XRSharedArenaLayout>();var delta=table.Layout.playSpaceAnchor.rotation*new Vector3(.27f,.48f,-.69f)*(arena?arena.LandscapeScale/.64f:1);camera.transform.SetPositionAndRotation(point+delta,Quaternion.LookRotation(-delta));
                texture=new RenderTexture(1280,920,24){antiAliasing=2};image=new Texture2D(texture.width,texture.height,TextureFormat.RGB24,false);camera.targetTexture=texture;string output=Path.Combine(LaunchParkOutput,"motion");Directory.CreateDirectory(output);
                double started=EditorApplication.timeSinceStartup;var times=new System.Collections.Generic.List<string>{"frame,time"};
                for(int i=0;i<72;i++)
                {
                    camera.Render();RenderTexture.active=texture;image.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(output,"frame-"+i.ToString("D4")+".png"),image.EncodeToPNG());times.Add(i+","+(EditorApplication.timeSinceStartup-started).ToString("F4",System.Globalization.CultureInfo.InvariantCulture));
                    double nextFrame=started+(i+1)/12d;while(EditorApplication.timeSinceStartup<nextFrame)await Frames(1);
                }
                File.WriteAllLines(Path.Combine(output,"frame-times.csv"),times);CaptureParkView(table.Layout,"05-final-environment",false);Write(new Job{id=SessionState.GetString(ParkMotionArmed+".id","capture"),command="capture-park-motion"},true,"72 actual Unity frames captured; no build or camera pose changes");
            }
            catch(Exception e){Write(new Job{id=SessionState.GetString(ParkMotionArmed+".id","capture"),command="capture-park-motion"},false,e.ToString());}
            finally{RenderTexture.active=previous;if(camera){camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(camera.gameObject);}if(texture){texture.Release();UnityEngine.Object.DestroyImmediate(texture);}if(image)UnityEngine.Object.DestroyImmediate(image);busy=false;SessionState.SetBool(ParkMotionArmed,false);}
        }
    }
}
#endif
