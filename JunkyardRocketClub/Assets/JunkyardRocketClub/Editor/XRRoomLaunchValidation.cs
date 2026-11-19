#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using JunkyardRocketClub.Multiplayer;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyRoomLaunch(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check,Func<string,Task> tap=null)
        {
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRRoomLaunch"));Directory.CreateDirectory(folder);
            var friends=s.heightWorkshop.Friends;HeightLanSession guest=null,host=null;
            var phases=new List<string>();bool countdownActors=false,flyingActors=false,propulsionAudio=false,countdownSilent=true,airflowVisible=false,apogeeVisible=false,countdownMusic=false,flyingMusic=false;
            var arrivalIds=new HashSet<string>();var arrivalEffects=new Dictionary<string,int>();var padPositions=new Dictionary<string,Vector3>();
            bool restoredDuringCountdown=false,stayedOnPad=true,bufferHidden=true,capturedArrival=false;var table=s.Tabletop;
            void ArrivalEffect(string kind,Vector3 point,bool record,string source){if(kind=="TELEPORT"&&source!=null)arrivalEffects[source]=arrivalEffects.GetValueOrDefault(source)+1;}
            bool muted=s.progress.data.muted;float volume=s.feedback.soundVolume;s.progress.data.muted=false;
            try
            {
                VerifyLaunchArrivalStages(s,check);table.Effects.Observed+=ArrivalEffect;
                check(WorkshopAssets.Active.matchWorld.contentHash==WorkshopAssets.Active.matchWorld.ComputeHash(),"The persisted match environment checksum matches its current physics revision");
                await friends.Enter(true,null,"发射回归",null,HeightMatchMode.HeightChallenge);host=friends.Network;
                await Until(()=>host.Connected,"Host did not connect",10);
                void Observe(){var phase=host.State?.phase.ToString();if(phase!=null&&(phases.Count==0||phases.Last()!=phase))phases.Add(phase);}
                host.Changed+=Observe;Observe();
                var invite=new Uri(host.Invite);guest=new GameObject("Launch validation peer").AddComponent<HeightLanSession>();guest.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);
                await guest.Join(HeightLanSession.MakeInvite("127.0.0.1",invite.Port,invite.AbsolutePath.Trim('/')),"第二名玩家");
                await Until(()=>guest.Connected&&host.State.members.Count==2,"Peer did not join",10);
                await guest.SendCommand("confirm");await Until(()=>host.State.members.First(m=>m.id==guest.ClientId).confirmed,"Peer did not ready",8);
                await host.SendCommand("start");await Until(()=>friends.Editing&&guest.State?.phase==HeightMatchPhase.Building,"Common build did not start",8);
                check(host.State.mode==HeightMatchMode.HeightChallenge&&host.State.round==1,"Two real LAN peers start Height Challenge in the MR workshop");
                var design=friends.Submission();check(HeightMatchRules.Validate(design,s.shop.catalog,out var problem,out _,host.State.Budget),"The MR submission passes authority validation: "+problem);
                File.WriteAllText(Path.Combine(folder,"submission.json"),JsonUtility.ToJson(design,true));
                await guest.SendCommand("submit",design);await Until(()=>host.State.members.First(m=>m.id==guest.ClientId).submitted,"Peer submission failed",8);
                await friends.Submit();
                double end=UnityEditor.EditorApplication.timeSinceStartup+90;
                while(host.State.phase!=HeightMatchPhase.Complete)
                {
                    Observe();File.WriteAllText(Path.Combine(folder,"phases.txt"),string.Join("\n",phases));
                    if(host.State.phase==HeightMatchPhase.Closed)throw new InvalidOperationException(host.State.reason+"\n"+host.Diagnostics);
                    if(UnityEditor.EditorApplication.timeSinceStartup>end)throw new TimeoutException("Multiplayer launch did not complete: "+host.State.phase+"\n"+host.Diagnostics);
                    if(host.State.phase==HeightMatchPhase.Buffering)bufferHidden&=table.Flights.All(f=>f.ArrivalPending&&f.ObservationParts.SelectMany(p=>p.GetComponentsInChildren<Renderer>(true)).All(r=>r.forceRenderingOff));
                    if(host.State.phase==HeightMatchPhase.Countdown)
                    {
                        countdownActors|=s.Tabletop.Flights.Count==2;countdownSilent&=s.Tabletop.Flights.All(f=>f.RecordedAudio==null||f.RecordedAudio.EventCount==0&&f.RecordedAudio.WaterGain==0&&f.RecordedAudio.GasGain==0);
                        foreach(var flight in table.Flights)
                        {
                            if(!padPositions.TryAdd(flight.Id,flight.MarkerPosition))stayedOnPad&=Vector3.Distance(padPositions[flight.Id],flight.MarkerPosition)<.0001f;
                            stayedOnPad&=Mathf.Approximately(flight.ModelDisplayScale,table.Layout.FlightModelScale);
                            if(flight.Arriving&&flight.ArrivalDissolve>0&&flight.ArrivalDissolve<1&&flight.ObservationParts.SelectMany(p=>p.GetComponentsInChildren<Renderer>(true)).Any(r=>r.sharedMaterials.Any(m=>m&&m.shader.name=="JRC/XR/Teleport Dissolve")))arrivalIds.Add(flight.Id);
                        }
                        if(arrivalIds.Count==2&&!capturedArrival&&table.Flights.All(f=>f.ArrivalDissolve>.2f&&f.ArrivalDissolve<.7f))
                        {
                            capturedArrival=true;var first=table.Flights[0];
                            var review=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRRoomTeleport"));Directory.CreateDirectory(review);
                            var diagnostics=new List<string>();var properties=new MaterialPropertyBlock();
                            foreach(var actor in table.Flights)foreach(var part in actor.ObservationParts)foreach(var renderer in part.GetComponentsInChildren<Renderer>(true))
                            {
                                renderer.GetPropertyBlock(properties);string global=properties.GetFloat("_Dissolve").ToString("F3");renderer.GetPropertyBlock(properties,0);
                                diagnostics.Add(actor.Id+"/"+part.name+"/"+renderer.name+" enabled="+renderer.enabled+" hidden="+renderer.forceRenderingOff+" shaders="+string.Join(",",renderer.sharedMaterials.Select(m=>m?m.shader.name:"null"))+" dissolve="+global+" slot0Empty="+properties.isEmpty+" slot0="+properties.GetFloat("_Dissolve").ToString("F3"));
                            }
                            File.WriteAllLines(Path.Combine(review,"arrival-renderers.txt"),diagnostics);
                            CaptureUsabilityDetail(s,"01-pad-teleport",first.MarkerPosition,table.Layout.playSpaceAnchor.rotation*new Vector3(.13f,.12f,-.24f),review,55);
                        }
                        restoredDuringCountdown|=table.Flights.Count==2&&host.State.deadline-host.ServerNow<2&&table.Flights.All(f=>!f.Arriving&&!f.ArrivalPending&&f.ObservationParts.SelectMany(p=>p.GetComponentsInChildren<Renderer>(true)).All(r=>!r.forceRenderingOff&&r.sharedMaterials.All(m=>!m||m.shader.name!="JRC/XR/Teleport Dissolve")));
                    }
                    if(host.State.phase==HeightMatchPhase.Flying){flyingActors|=s.Tabletop.Flights.Count==2;propulsionAudio|=s.Tabletop.Flights.Any(f=>f.RecordedAudio!=null&&(f.RecordedAudio.WaterGain>0||f.RecordedAudio.GasGain>0));airflowVisible|=s.Tabletop.Flights.Any(f=>f.Airflow.VisibleWisps>0);apogeeVisible|=s.Tabletop.Flights.Any(f=>f.ApogeeLabel.Showing);}
                    var atmosphere=s.Tabletop.Layout.GetComponent<XRParkAtmosphere>();countdownMusic|=host.State.phase==HeightMatchPhase.Countdown&&atmosphere.AudioCountdown&&atmosphere.Duck<.9f;flyingMusic|=host.State.phase==HeightMatchPhase.Flying&&atmosphere.AudioFlying&&atmosphere.Duck<.6f;
                    await Frames(1);
                }
                Observe();check(new[]{"Computing","Buffering","Countdown","Flying","Complete"}.All(phases.Contains),"Submission visits simulation, buffering, countdown and flight before final results");
                check(countdownActors&&flyingActors,"Both rocket actors exist during MR countdown and actual flight");
                check(bufferHidden&&arrivalIds.Count==2&&arrivalEffects.Count==2&&arrivalEffects.Values.All(count=>count==1),"Both players' buffered rockets dissolve onto their pads with exactly one teleport pulse per rocket");
                check(stayedOnPad&&restoredDuringCountdown,"The teleport does not fly between locations, change rocket scale or persist into launch");
                check(host.Replays.Count==2&&host.Replays.Values.All(c=>c.duration>1&&c.peak>0&&c.frames.Count>2),"Both accepted submissions produce nonempty physical flights");
                check(host.State.members.All(m=>m.roundScore>0),"Height Challenge awards measured flight scores rather than closing the room");
                await Frames(6);check(countdownSilent&&propulsionAudio,"Real multiplayer recordings stay silent during countdown and drive propulsion sound during flight");
                check(s.Tabletop.Flights.All(f=>f.RecordedAudio?.EventCount>=3&&f.RecordedAudio.LandingCount==1),"Each real MR rocket plays its flight milestones and exactly one landing contact");
                check(airflowVisible&&apogeeVisible,"Real authority-generated flights display speed wisps during ascent and temporary measured height at apogee");
                check(countdownMusic&&flyingMusic,"The actual MR music reads multiplayer countdown and flight phases without requiring the solo session phase to change");
                var clip=host.Replays.Values.First();var peak=clip.events.First(e=>e.kind=="APOGEE");int particles=s.Tabletop.Effects.ApogeeCount;
                using(var probe=new XRTabletopFlight(s,s.Tabletop.Board,"seek-audio-probe","seek",clip,0,Color.white))
                {
                    probe.Render(0,50,true,false,s.rig.view,false);float at=Mathf.Min(clip.duration-.25f,peak.time+.05f);probe.Render(at,50,true,false,s.rig.view,false);
                    check(probe.RecordedAudio.EventCount==0&&s.Tabletop.Effects.ApogeeCount==particles,"Paused replay seeking does not trigger historical sounds or apogee particles");
                    probe.Render(at+.016f,50,true,false,s.rig.view,true);
                    check(probe.RecordedAudio.EventCount==0&&s.Tabletop.Effects.ApogeeCount==particles,"Resuming after a seek does not backfill past launch or apogee feedback");
                }
                await Until(()=>ui.RoomPhaseWindow!=null&&ui.RoomPhaseWindow.InputReady,"Real final results did not open the native MR window",8);
                check(ui.WindowFocused&&ui.Popup==null&&(ui.MobileWindows==null||!ui.MobileWindows.SharedWindowOpen),"A real two-peer match finishes in the native MR scoreboard without a phone overlay");
                if(tap!=null)
                {
                    // An unfocused Editor can stop drawing Game view during a long
                    // flight. Populate the native world-panel picking data with a
                    // main-camera frame before exercising the real XRI fingertip.
                    var camera=s.rig.view;var previous=camera.targetTexture;
                    var target=new RenderTexture(camera.pixelWidth,camera.pixelHeight,24);
                    try{camera.targetTexture=target;camera.Render();}
                    finally{camera.targetTexture=previous;target.Release();UnityEngine.Object.DestroyImmediate(target);}
                    await Frames(3);
                    await tap("room-phase-primary");await Until(()=>friends.InRoom,"Native final action did not return to the room",8);await Frames(10);
                    check(ui.RoomPhaseWindow==null&&!ui.WindowFocused,"Native near-touch return action reaches the authoritative room and releases result focus");
                }
            }
            finally
            {
                table.Effects.Observed-=ArrivalEffect;
                if(host){File.WriteAllText(Path.Combine(folder,"diagnostics.txt"),host.Diagnostics);File.WriteAllText(Path.Combine(folder,"phases.txt"),string.Join("\n",phases));}
                if(guest){await guest.LeaveRoom();UnityEngine.Object.DestroyImmediate(guest.gameObject);}
                if(friends.Active)friends.Leave();await Frames(5);s.progress.data.muted=muted;s.feedback.soundVolume=volume;
            }
        }
        static void RepairMatchWorldRevision()
        {
            const string path="Assets/JunkyardRocketClub/Verification/HeightVerificationWorld.asset";
            var world=UnityEditor.AssetDatabase.LoadAssetAtPath<Verification.HeightVerificationWorld>(path);
            if(!world)throw new InvalidOperationException("Missing match environment");
            string current=world.revision,currentHash=world.ComputeHash();if(world.contentHash==currentHash)return;
            if(current!="HeightWorkshop-6000.6.5f1-p12-fixed72-v1")throw new InvalidOperationException("Unexpected match environment revision; recapture and validate it explicitly");
            try
            {
                world.revision="HeightWorkshop-6000.6.5f1-p10-fixed72-v1";
                if(world.ComputeHash()!=world.contentHash)throw new InvalidOperationException("Match geometry or settings also changed; refusing to reseal an unverified environment");
            }
            finally{world.revision=current;}
            world.contentHash=currentHash;UnityEditor.EditorUtility.SetDirty(world);UnityEditor.AssetDatabase.SaveAssetIfDirty(world);
        }
    }
}
#endif
