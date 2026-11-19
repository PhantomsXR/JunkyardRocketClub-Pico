#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyEnvironmentContinuity(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var table=s.Tabletop;var air=table.Layout.GetComponent<XRParkAtmosphere>();var weather=table.Weather;var friends=s.heightWorkshop.Friends;
            var presence=table.GetComponent<XRTabletopPresence>();var observation=table.GetComponent<JrcWorkshopObservation>();
            bool presenceEnabled=presence.enabled,observationEnabled=observation&&observation.enabled,capture=presence.Voice.CaptureAllowed;
            bool listenerPause=AudioListener.pause,background=Application.runInBackground;float scale=Time.timeScale,volume=s.feedback.soundVolume;
            bool musicMuted=s.progress.data.xrMusicMuted,ambienceMuted=s.progress.data.xrAmbienceMuted,reduced=s.progress.data.uiReduceMotion;
            bool airFocus=(bool)typeof(XRParkAtmosphere).GetField("focused",flags).GetValue(air),weatherFocus=(bool)typeof(XRTabletopWeather).GetField("focused",flags).GetValue(weather);
            HeightLanSession net=null;HeightMatchSnapshot original=null;
            var stateProperty=typeof(HeightLanSession).GetProperty("State");
            try
            {
                presence.Voice.CaptureAllowed=false;Application.runInBackground=true;s.feedback.soundVolume=.6f;
                s.progress.data.xrMusicMuted=s.progress.data.xrAmbienceMuted=s.progress.data.uiReduceMotion=false;
                air.SendMessage("OnApplicationPause",false);weather.SendMessage("OnApplicationPause",false);
                await friends.Enter(true,null,"环境连续性回归",null,HeightMatchMode.HeightChallenge);net=friends.Network;
                await Until(()=>net.Connected&&!ui.RoomConnectionShowing,"Environment fixture did not connect",12);
                original=net.State;presence.enabled=false;if(observation)observation.enabled=false;net.enabled=false;
                var state=JsonUtility.FromJson<HeightMatchSnapshot>(JsonUtility.ToJson(original));
                var profiles=weather.profiles;state.weatherAt=net.ServerNow-3;
                // A gameplay/listener pause is distinct from an OS application
                // suspension. Shared environment presentation must keep running.
                AudioListener.pause=true;Time.timeScale=0;
                air.SendMessage("OnApplicationFocus",false);weather.SendMessage("OnApplicationFocus",false);
                foreach(var kind in new[]{RocketWeatherKind.Rain,RocketWeatherKind.Snow,RocketWeatherKind.Typhoon})
                {
                    state.weather=profiles.Profile(kind,641);state.weatherHash=state.weather.Hash;
                    foreach(var phase in new[]{HeightMatchPhase.Lobby,HeightMatchPhase.Building,HeightMatchPhase.Computing,HeightMatchPhase.Buffering,HeightMatchPhase.Countdown,HeightMatchPhase.Flying,HeightMatchPhase.Results,HeightMatchPhase.Complete})
                    {
                        state.phase=phase;state.revision++;stateProperty.SetValue(net,state);await Frames(4);
                        float before=weather.PresentationTime;int musicBefore=air.Music.timeSamples;float pollenBefore=air.Pollen.time;
                        var mesh=weather.Volume.GetComponent<MeshFilter>().sharedMesh;var vertex=mesh.vertices[0];await Frames(12);
                        check(weather.Current.kind==kind&&weather.VisibleParticles>0&&weather.PresentationTime>before&&Vector3.Distance(vertex,mesh.vertices[0])>.00001f,"Shared precipitation keeps moving in "+kind+"/"+phase);
                        check(!air.Suspended&&air.Music.isPlaying&&air.Music.volume>0&&air.Music.timeSamples!=musicBefore,"Actual BGM playback advances in "+kind+"/"+phase);
                        check(air.Pollen.isPlaying&&air.Pollen.time!=pollenBefore,"Ambient particles continue independently of gameplay time in "+kind+"/"+phase);
                    }
                }
                check(air.Music.ignoreListenerPause&&air.Water.ignoreListenerPause&&weather.RainAudio.ignoreListenerPause,"Ambient audio owns its application lifecycle instead of the replay listener pause");
                air.SendMessage("OnApplicationPause",true);weather.SendMessage("OnApplicationPause",true);await Frames(4);
                float frozen=weather.PresentationTime;int pausedSamples=air.Music.timeSamples;await Frames(12);
                check(air.Suspended&&air.Music.volume==0&&air.Music.timeSamples==pausedSamples&&weather.PresentationTime==frozen&&weather.VisibleParticles==0,"A real application suspension still silences audio and stops weather presentation");
                air.SendMessage("OnApplicationPause",false);weather.SendMessage("OnApplicationPause",false);await Frames(16);
                check(!air.Suspended&&air.Music.isPlaying&&air.Music.timeSamples!=pausedSamples&&weather.PresentationTime>frozen&&weather.VisibleParticles>0,"Application resume restores actual playback and the common room weather clock");
                var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRContinuityCorrections"));Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder,"environment-scope.json"),"{\"weatherKinds\":3,\"phasesPerKind\":8,\"realAudioSamplesChecked\":true,\"physicsClockChanged\":false,\"playerBuild\":false}");
            }
            finally
            {
                Time.timeScale=scale;AudioListener.pause=listenerPause;
                air.SendMessage("OnApplicationPause",false);weather.SendMessage("OnApplicationPause",false);
                air.SendMessage("OnApplicationFocus",airFocus);weather.SendMessage("OnApplicationFocus",weatherFocus);
                if(net&&original!=null){stateProperty.SetValue(net,original);net.enabled=true;}if(friends.Active)friends.Leave();
                presence.enabled=presenceEnabled;presence.Voice.CaptureAllowed=capture;if(observation)observation.enabled=observationEnabled;
                s.progress.data.xrMusicMuted=musicMuted;s.progress.data.xrAmbienceMuted=ambienceMuted;s.progress.data.uiReduceMotion=reduced;s.feedback.soundVolume=volume;Application.runInBackground=background;ui.ClosePopover();ui.Refresh();
            }
        }
    }
}
#endif
