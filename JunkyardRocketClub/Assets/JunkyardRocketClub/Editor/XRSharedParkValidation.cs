#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static JunkyardRocketClub.Multiplayer.HeightMatchReplay ParkReplayFixture;
        static void CaptureFourWorkstations(WorkshopSession s)
        {
            var arena=s.Tabletop.Layout.GetComponent<XRSharedArenaLayout>();var source=s.Tabletop.Assembly.DisplayRoot;var preview=new GameObject("Temporary four-person layout preview");var origin=s.Tabletop.Layout.assemblyAnchor;
            try
            {
                for(int i=1;i<4;i++)
                {
                    var copy=UnityEngine.Object.Instantiate(source.gameObject,preview.transform);copy.name="Seat "+(i+1)+" · arrangement preview";var pose=arena.workstations[i];copy.transform.SetPositionAndRotation(pose.position+pose.rotation*(Quaternion.Inverse(origin.rotation)*(source.position-origin.position)),pose.rotation*Quaternion.Inverse(origin.rotation)*source.rotation);copy.transform.localScale=source.lossyScale;
                    foreach(var behaviour in copy.GetComponentsInChildren<MonoBehaviour>(true))UnityEngine.Object.DestroyImmediate(behaviour);foreach(var collider in copy.GetComponentsInChildren<Collider>(true))UnityEngine.Object.DestroyImmediate(collider);
                }
                var go=new GameObject("Four-seat review camera");var camera=go.AddComponent<Camera>();camera.CopyFrom(s.rig.view);camera.stereoTargetEye=StereoTargetEyeMask.None;camera.enabled=false;camera.fieldOfView=49;camera.GetUniversalAdditionalCameraData().allowXRRendering=false;camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
                var point=arena.Center+Vector3.up*.12f;var delta=s.Tabletop.Layout.playSpaceAnchor.rotation*new Vector3(.96f,1.04f,-1.45f)*(arena.WorkCentreRadius/.53f);camera.transform.SetPositionAndRotation(point+delta,Quaternion.LookRotation(-delta));
                var rt=new RenderTexture(1900,1400,24){antiAliasing=4};var previous=RenderTexture.active;camera.targetTexture=rt;
                try{camera.Render();RenderTexture.active=rt;var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(LaunchParkOutput,"four-player-arrangement.png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);}
                finally{RenderTexture.active=previous;camera.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(go);}
            }
            finally{UnityEngine.Object.DestroyImmediate(preview);}
        }
        static async Task VerifySharedPark(WorkshopSession s,Action<bool,string> check,Func<string,bool,Task> tap)
        {
            var table=s.Tabletop;var ui=table.Workspace.UI;var arena=table.Layout.GetComponent<XRSharedArenaLayout>();var air=table.Layout.GetComponent<XRParkAtmosphere>();
            check(arena&&arena.launchPads.Length==4&&arena.launchPads.All(p=>p)&&arena.workstations.All(p=>p),"The shared lake has four numbered launch pads and four independent work anchors");
            float min=Enumerable.Range(0,4).SelectMany(i=>Enumerable.Range(i+1,3-i).Select(j=>Vector3.Distance(arena.workstations[i].position,arena.workstations[j].position))).Min();
            check(min>arena.workRadius*2+.10f,"Adjacent 60 cm assembly regions retain more than 10 cm separation: "+min.ToString("F3")+" m between centres");
            check(arena.workstations[0]==table.Layout.assemblyAnchor&&Vector3.Distance(arena.workstations[0].localPosition,new Vector3(-.04f,.029f,-.05f))<.001f,"The local real-scale assembly anchor preserves its existing reach position");
            check(air&&air.musicClip&&air.waterClip&&air.birdClip&&air.musicClip.length>40&&air.windSocks.Length==2,"The scene contains original looping music, spatial water, sparse birds and two animated wind props");
            check(air.Music&&air.Water&&air.Birds&&air.Music.spatialBlend==0&&air.Water.spatialBlend>.8f&&air.Birds.spatialBlend==1,"Music stays local and non-positional while pond and bird layers use separate 3D emitters");
            check(s.GetComponentsInChildren<WorkshopAmbience>(true).All(a=>!a.enabled),"Legacy environment ambience is disabled so the new sound bed is not doubled");
            check(air.Pollen.main.maxParticles<=24&&air.LaunchSpray.main.maxParticles<=96&&!air.Pollen.GetComponent<ParticleSystemRenderer>().receiveShadows,"Environmental particles are bounded and use an unshadowed lightweight renderer");
            float master=s.feedback.soundVolume;s.feedback.soundVolume=.7f;await Frames(35);
            var wind=air.windSocks[0];var before=wind.localRotation;await Frames(18);check(Quaternion.Angle(before,wind.localRotation)>.05f,"The windsock moves gently in the authored breeze");
            s.progress.data.uiReduceMotion=true;await Frames(5);before=wind.localRotation;await Frames(12);check(Quaternion.Angle(before,wind.localRotation)<.001f&&!air.Pollen.isPlaying,"Reduce motion stops wind movement and clears ambient particles");s.progress.data.uiReduceMotion=false;
            air.SendMessage("OnApplicationPause",true);await Frames(4);float time=air.Music.time;await Frames(12);check(air.Suspended&&air.Music.volume==0&&air.Water.volume==0&&Mathf.Abs(air.Music.time-time)<.05f,"Application pause silences the soundscape and pauses musical playback");air.SendMessage("OnApplicationPause",false);await Frames(30);check(!air.Suspended&&air.Music.volume>0&&air.Water.volume>0,"Resuming restores the layered soundscape without restarting the track");
            await tap("dock-menu",false);await Frames(30);await tap("settings-open",false);await tap("sound-toggle",false);await tap("xr-music-toggle",false);await Frames(5);
            check(s.progress.data.xrMusicMuted&&air.Music.volume==0&&air.Water.volume>0,"Native music mute leaves the pond ambience audible");await tap("xr-music-toggle",false);await tap("xr-ambience-toggle",false);await Frames(5);check(s.progress.data.xrAmbienceMuted&&air.Water.volume==0&&air.Music.volume>0,"Native ambience mute preserves the independent music layer");await tap("xr-ambience-toggle",false);await tap("sound-master-toggle",false);await Frames(5);check(air.Music.volume==0&&air.Water.volume==0&&air.Birds.volume==0,"The existing master sound preference silences every new audio layer");await tap("sound-master-toggle",false);await tap("popover-close",false);await Frames(30);s.feedback.soundVolume=master;
            s.RestoreDesign(JunkyardRocketClub.Multiplayer.HeightMatchRules.Starter(s.shop.catalog));await Frames(20);CaptureFourWorkstations(s);
            var clip=ParkReplayFixture;if(clip==null)throw new InvalidOperationException("The native flight recording fixture is unavailable");var replays=new Dictionary<string,JunkyardRocketClub.Multiplayer.HeightMatchReplay>();for(int i=0;i<4;i++)replays["seat-"+i]=clip;
            table.BeginReplays(replays);await Frames(5);check(table.Flights.Count==4&&table.Flights.Select((flight,i)=>Vector3.ProjectOnPlane(flight.RootPosition-arena.launchPads[i].position,Vector3.up).magnitude).All(d=>d<.005f),"Four recorded rockets start on their own authored shoreline pads instead of a flat comparison row");CaptureParkView(table.Layout,"four-pad-replay",false);
        }
    }
}
#endif
