#if UNITY_EDITOR
using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyExperienceFeedback(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            var gate=new XRSocketFeedbackGate();var token=new object();
            check(gate.Step(token,true,.04f,1),"Entering a ready socket emits one readiness cue");
            bool repeated=false;for(int i=0;i<30;i++)repeated|=gate.Step(token,i%2==0,.065f+i%2*.001f,1.02f+i*.02f);
            check(!repeated,"Small hand jitter around the capture threshold cannot repeatedly announce readiness");
            gate.Step(token,false,.10f,2);gate.Step(token,false,.10f,2.2f);check(gate.Step(token,true,.04f,2.3f),"Deliberately leaving and returning re-arms the socket feedback");
            gate.Step(null,false,1,3);check(!gate.Step(null,true,0,3.2f),"Tracking loss or no held material cannot emit an assembly cue");
            var feedback=s.feedback;float volume=feedback.soundVolume;var point=s.Tabletop.Layout.assemblyAnchor.position;var part=Array.Find(s.shop.catalog,p=>p.id=="F01");
            try
            {
                feedback.soundVolume=.6f;await Frames(8);int events=feedback.AudioEventCount,completed=feedback.SpatialAssemblyCount,pulses=s.Tabletop.Effects.AssemblyCount;
                using(var cancelled=feedback.BeginSpatialAssembly(point,Color.green,part)){feedback.Play("snap",Vector3.one*100);feedback.Play("snap-paper",Vector3.one*100);}
                check(feedback.AudioEventCount==events&&feedback.SpatialAssemblyCount==completed,"An unsuccessful assembly transaction discards queued sounds and success feedback");
                using(var group=feedback.BeginSpatialAssembly(point,Color.green,part))
                {for(int i=0;i<3;i++)feedback.AssemblyAudio(part,Vector3.one*100);check(feedback.AudioEventCount==events,"Grouped part sounds are deferred until assembly actually succeeds");group.Commit();}
                check(feedback.AudioEventCount==events+1&&feedback.SpatialAssemblyCount==completed+1,"A three-part installation produces exactly one material-specific success cue");
                check(Vector3.Distance(feedback.LastSpatialAssemblyPoint,point)<.0001f&&feedback.LastAudioClip.StartsWith("snap-paper",StringComparison.Ordinal),"Success feedback uses the visible socket position and the selected material sound");
                check(s.Tabletop.Effects.AssemblyCount==pulses+1&&Vector3.Distance(s.Tabletop.Effects.LastAssemblyPosition,point)<.0001f,"The success pulse uses the visible tabletop particle pool instead of hidden legacy renderers");
                var root=new GameObject("Recorded audio validation");
                try
                {
                    using var audio=new XRRecordedFlightAudio(root.transform,feedback);
                    audio.Tick(12,0,true,point);check(audio.WaterGain>0&&audio.GasGain==0,"Recorded water thrust drives its own spatial sound layer");
                    audio.Tick(0,12,true,point);check(audio.GasGain>0&&audio.WaterGain==0,"Recorded gas thrust switches to the gas layer without a stale water loop");
                    audio.Tick(0,0,false,point);check(audio.GasGain==0&&audio.WaterGain==0,"Coasting, countdown and idle playback stop propulsion loops");
                    audio.Launch(0,point);audio.Beat("GROUND_CONTACT",point);int count=audio.EventCount;audio.Beat("LANDED",point);
                    check(count==2&&audio.EventCount==count,"Liftoff and contact are distinct; landing is not announced twice");
                    audio.Rewind();audio.Launch(3,point);check(audio.EventCount==count,"Seeking into a replay does not invent a new launch sound");
                    feedback.soundVolume=0;audio.Tick(12,0,true,point);audio.Beat("APOGEE",point,true);
                    check(audio.WaterGain==0&&audio.GasGain==0&&audio.EventCount==count,"Global sound mute silences replay propulsion and milestone sounds");
                }
                finally{UnityEngine.Object.DestroyImmediate(root);}
            }
            finally{feedback.soundVolume=volume;}
            var original=s.CurrentReport;string profile=JsonUtility.ToJson(s.progress.data);
            try
            {
                typeof(WorkshopSession).GetProperty("CurrentReport").SetValue(s,new FlightReport{completed=true,peak=12.3f});ui.ShowTutorialComplete();
                check(ui.Popup.Root.Q<UnityEngine.UIElements.Label>("tutorial-completion").text.Contains("12.3")&&ui.Popup.Root.Q<UnityEngine.UIElements.Label>("tutorial-completion").text.Contains("瓶体和喷嘴"),"The existing tutorial completion label shows measured height and the first independent assembly action");
                typeof(WorkshopSession).GetProperty("CurrentReport").SetValue(s,new FlightReport{completed=true,failure="BOTTLE BURST"});ui.ShowTutorialComplete();
                check(ui.Popup.Root.Q<UnityEngine.UIElements.Label>("tutorial-completion").text.Contains("承压"),"A failed practice report gives an honest outcome instead of a generic success message");
                check(JsonUtility.ToJson(s.progress.data)==profile,"Presenting the tutorial outcome never changes progression, wallet or tutorial completion flags");
            }
            finally{ui.ClosePopover();typeof(WorkshopSession).GetProperty("CurrentReport").SetValue(s,original);}
        }
    }
}
#endif
