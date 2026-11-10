#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using JunkyardRocketClub.Multiplayer;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyRoomPresencePolish(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check,XRPokeInteractor poke,Action<Vector3> move,Action away)
        {
            const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRRoomPresencePolish"));Directory.CreateDirectory(folder);
            var presence=s.Tabletop.GetComponent<XRTabletopPresence>();var voice=presence.Voice;var mix=s.feedback.RoomMix;
            var atmosphere=s.Tabletop.Layout.GetComponent<XRParkAtmosphere>();bool parkFocused=(bool)typeof(XRParkAtmosphere).GetField("focused",flags).GetValue(atmosphere);
            var peers=new List<HeightLanSession>();var senders=new List<XRAvatarValidationSender>();var audio=new List<XRRecordedFlightAudio>();GameObject audioRoot=null;
            bool capture=voice.CaptureAllowed,muted=s.progress.data.muted,reduced=s.progress.data.uiReduceMotion,hadMute=PlayerPrefs.HasKey("JRC.XR.VoiceMuted");int savedMute=PlayerPrefs.GetInt("JRC.XR.VoiceMuted");float volume=s.feedback.soundVolume;
            var friends=s.heightWorkshop.Friends;
            void Invoke(Button b)=>typeof(Clickable).GetMethod("Invoke",flags).Invoke(b.clickable,new object[]{null});
            try
            {
                atmosphere.SendMessage("OnApplicationFocus",true);voice.CaptureAllowed=false;voice.SetMuted(true);voice.SetDeafened(false);s.progress.data.muted=false;s.progress.data.uiReduceMotion=false;s.feedback.soundVolume=.6f;
                s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));
                await friends.Enter(true,null,"语音回归",null,HeightMatchMode.HeightChallenge);var host=friends.Network;await Until(()=>host.Connected,"Room host did not connect",10);
                var invite=new Uri(host.Invite);
                for(int i=0;i<3;i++)
                {
                    var peer=new GameObject("Room polish peer "+i).AddComponent<HeightLanSession>();peers.Add(peer);peer.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);
                    await peer.Join(HeightLanSession.MakeInvite("127.0.0.1",invite.Port,invite.AbsolutePath.Trim('/')),"玩家 "+(i+2));await Until(()=>peer.Connected,"Room polish peer did not connect",10);peer.EnableVoice(true);
                    var pose=new XRTabletopPose{reference=1,avatarId="crew",customAvatar=true,appearance=new XRAvatarRecipe(),headTracked=true,leftTracked=true,rightTracked=true,head=new Vector3(0,.62f,-.4f),left=new Vector3(-.22f,.17f,-.08f),right=new Vector3(.22f,.17f,-.08f),headRotation=Quaternion.Euler(6,0,0)};
                    senders.Add(new XRAvatarValidationSender(peer,pose));
                }
                await Until(()=>host.State.members.Count==4&&presence.AvatarCount==3&&presence.Avatars.Values.All(a=>a.Fresh&&a.HeadVisibility>.99f),"Four-member room did not become visible",15);
                await Until(()=>host.VoiceConnected&&peers.All(p=>p.VoiceConnected),"Authenticated voice channels did not connect",12);
                check(mix&&mix.Active&&presence.AvatarCount==3&&!presence.Avatars.ContainsKey(host.ClientId),"Four real LAN members share a room mix and three remote avatars; the local avatar remains hidden");
                check(!voice.MicrophoneRunning,"Synthetic room validation never opens a real microphone");
                audioRoot=new GameObject("Room flight mix validation");
                for(int i=0;i<4;i++)audio.Add(new XRRecordedFlightAudio(audioRoot.transform,s.feedback));
                for(int i=0;i<12;i++){foreach(var f in audio)f.Tick(12,0,true,s.Tabletop.Board.position);await Frames(1);}
                float baseline=audio.Sum(a=>a.WaterGain+a.GasGain);
                check(baseline>0&&baseline<=.40f*s.feedback.soundVolume+.001f,"Four simultaneous physical propulsion demands share a bounded room-wide loop budget");
                foreach(var f in audio)f.Beat("LIFTOFF",s.Tabletop.Board.position);
                check(audio.Sum(a=>a.EventGain)<=.65f*s.feedback.soundVolume+.001f,"Simultaneous launch beats are capped immediately rather than multiplying their full volume");
                var samples=Enumerable.Range(0,HeightVoiceCodec.Samples).Select(i=>.22f*Mathf.Sin(i*2*Mathf.PI*440/HeightVoiceCodec.Rate)).ToArray();
                float musicBefore=atmosphere.Music.volume,waterBefore=atmosphere.Water.volume,windBefore=atmosphere.Wind.volume;
                for(int i=0;i<20;i++){await peers[0].SendVoiceFrame(samples);foreach(var f in audio)f.Tick(12,0,true,s.Tabletop.Board.position);await Task.Delay(20);}
                await Until(()=>voice.Speakers.TryGetValue(peers[0].ClientId,out var speaker)&&speaker.RenderedSamples>0&&speaker.PeakOutput>.05f,"Real voice DSP did not receive decoded samples",5);
                check(mix.SpeechGain<.4f&&audio.Sum(a=>a.WaterGain+a.GasGain)<baseline*.45f,"Authenticated speech smoothly lowers all rocket loops without changing their physical thrust demand");
                check(musicBefore>0&&waterBefore>0&&windBefore>0&&atmosphere.Music.volume<musicBefore*.65f&&atmosphere.Water.volume<waterBefore*.65f&&atmosphere.Wind.volume<windBefore*.65f,"Real peer speech ducks the actual MR music, pond and breeze sources rather than the disabled legacy component");
                int birdPhrases=atmosphere.BirdPhraseCount;typeof(XRParkAtmosphere).GetField("birdAt",flags).SetValue(atmosphere,Time.unscaledTime-1);await Frames(2);
                check(atmosphere.BirdPhraseCount==birdPhrases,"Bird phrases do not start over active room speech");
                check(voice.Speakers[peers[0].ClientId].Source.volume==1&&voice.Speakers[peers[0].ClientId].Source.priority<48,"Voice playback keeps its own gain and a higher playback priority than flight effects");
                await Until(()=>mix.SpeechGain>.99f,"Room mix did not release after speech",3);
                await Until(()=>atmosphere.Music.volume>=musicBefore*.9f,"The real BGM did not restore after speech",3);
                check(atmosphere.Water.volume>0&&atmosphere.Wind.volume>0,"Actual outdoor ambience resumes smoothly after the speech hold");
                check(mix.AmbienceGain<=.71f,"Room flight also makes the existing ambient bed less prominent");
                voice.MuteUser(peers[0].ClientId,true);
                for(int i=0;i<6;i++){await peers[0].SendVoiceFrame(samples);await Task.Delay(20);}
                check(!voice.AnySpeaking&&mix.SpeechGain>.99f&&voice.Speakers[peers[0].ClientId].BufferedSamples==0,"A muted participant neither plays queued speech nor continues ducking the room");
                voice.MuteUser(peers[0].ClientId,false);
                foreach(var f in audio)f.Stop();await Frames(2);
                check(audio.All(a=>a.LoopDemand==0&&a.EventGain==0)&&Mathf.Approximately(mix.LoopGain,mix.SpeechGain),"Stopping or rewinding releases the flight budget independently of any remaining speech duck");
                ui.ShowRoomMembers();await Until(()=>ui.Buttons.ContainsKey("room-player-"+host.ClientId)&&ui.IsReady(ui.Buttons["room-player-"+host.ClientId]),"Native member row did not settle",10);await Frames(4);
                var local=ui.Buttons["room-player-"+host.ClientId];var remote=ui.Buttons["room-player-"+peers[0].ClientId];var tile=ui.Surfaces.Single(p=>p.Root.Contains(local));var tilePose=new Pose(tile.Transform.position,tile.Transform.rotation);var rect=local.layout;
                check(local.ClassListContains("selected")&&voice.MemberStatus(host.ClientId,true).State==XRMemberVoiceState.Muted&&local.Q<HeightIcon>().Symbol=="microphone-off","The existing own member stays highlighted and correctly shows the initially muted microphone");
                check(voice.MemberStatus(peers[1].ClientId,true).State==XRMemberVoiceState.Listening,"A silent remote participant is described as listening, never guessed to have an open or closed microphone");
                typeof(XRRoomVoice).GetField("captureError",flags).SetValue(voice,"麦克风未授权");ui.Refresh();
                check(voice.MemberStatus(host.ClientId,true).State==XRMemberVoiceState.PermissionRequired&&local.tooltip==ClubLocale.Translate("麦克风未授权")&&local.ClassListContains("selected"),"Permission failure is exposed on the same highlighted member control");
                move(ui.ButtonWorldPoint(local.name)-tile.Transform.forward*.04f);
                await Until(()=>ui.MemberVoiceTooltip?.Visible==true,"Tracked hand approach did not reveal member voice status",4);
                check(ui.MemberVoiceTooltip.Root.Q<Label>("member-voice-status").text==ClubLocale.Translate("麦克风未授权")&&ui.MemberVoiceTooltip.Passive&&!ui.MemberVoiceTooltip.Document.GetComponent<BoxCollider>().enabled,"The existing tooltip shell displays voice status at normal type size and cannot steal input");
                var tip=ui.MemberVoiceTooltip;var tipAt=tip.Transform.position;var head=s.rig.view.transform;var headPose=new Pose(head.position,head.rotation);
                try{head.position+=Vector3.right*.08f;await Frames(2);check(Vector3.Distance(tipAt,tip.Transform.position)<.001f&&Vector3.Dot(-tip.Transform.forward,(head.position-tip.Transform.position).normalized)>.999f,"Member tooltip keeps the button anchor while facing the viewer without head-following");}
                finally{head.SetPositionAndRotation(headPose.position,headPose.rotation);}
                await Until(()=>tip.Root.resolvedStyle.opacity>.99f,"Member tooltip did not finish revealing",3);
                CaptureUsabilityDetail(s,"01-member-voice-tooltip",tip.Transform.position,-tip.Transform.forward*.38f,folder,55);away();await Frames(3);
                Invoke(local);ui.Refresh();check(!voice.Muted&&voice.CaptureError==null&&!voice.MicrophoneRunning,"Clicking the same own-member control retries a failed microphone without a new settings entry or test recording");voice.SetMuted(true);
                Invoke(remote);ui.Refresh();check(voice.IsUserMuted(peers[0].ClientId)&&voice.MemberStatus(peers[0].ClientId,true).State==XRMemberVoiceState.Silenced,"The original remote-member button still mutes that participant locally");Invoke(remote);
                host.EnableVoice(false);await Until(()=>!host.VoiceConnected,"Voice disable did not close its transport",4);ui.Refresh();
                check(local.Q<HeightIcon>().Symbol=="clock"&&voice.MemberStatus(host.ClientId,true).State==XRMemberVoiceState.Connecting,"Voice transport reconnecting uses the original icon area rather than a misleading live microphone");
                Invoke(local);await Until(()=>host.VoiceConnected,"Own member control did not reconnect voice",12);ui.Refresh();
                check(local.layout==rect&&tile.Transform.position==tilePose.position&&tile.Transform.rotation==tilePose.rotation&&!ui.Buttons.ContainsKey("voice-open"),"State changes and reconnect preserve member geometry, own highlight and the removed voice-settings entry");
                ui.OpenUtility("room-rules");await Frames(3);check(!ui.MemberVoiceTooltip.Visible&&ui.WindowFocused,"An existing full window hides the voice tooltip together with the rest of the tabletop UI");ui.ClosePopover();

                var first=presence.Avatars[peers[0].ClientId];var driver=senders[0].pose;
                await Until(()=>first.ArrivalProgress>=1&&first.HeadVisibility>.99f,"Original arrival did not finish",5);int arrivals=first.ArrivalCount;
                var wrist=first.skeleton.leftWrist;var wristPose=new Pose(wrist.localPosition,wrist.localRotation);
                driver.leftTracked=false;driver.leftJointMask=0;driver.leftJoints=null;
                await Until(()=>!first.Target.leftTracked&&first.LeftVisibility<1,"Lost-hand packet did not arrive",5);
                check(first.Fresh&&first.LeftVisibility>0&&first.LeftVisibility<1&&first.HeadVisibility>.99f&&first.RightVisibility>.99f,"Left-hand loss begins a cosmetic fade while head, right hand and strict pose freshness remain independent");
                check(Vector3.Distance(wrist.localPosition,wristPose.position)<.001f&&Quaternion.Angle(wrist.localRotation,wristPose.rotation)<.1f,"An untracked limb holds its last local pose instead of resetting to a bind pose during fade-out");
                var block=new MaterialPropertyBlock();first.skeleton.leftHandSkin.GetPropertyBlock(block);
                check(block.GetFloat("_TrackingVisibility")>0&&block.GetFloat("_TrackingVisibility")<1&&first.skeleton.leftHandSkin.enabled,"Tracking fade uses a separate shader property while keeping the renderer until it is invisible");
                CaptureUsabilityDetail(s,"02-avatar-hand-fade",first.head.position,first.transform.rotation*new Vector3(.15f,.02f,1.1f),folder,55);
                await Until(()=>first.LeftVisibility==0&&!first.skeleton.leftHandSkin.enabled,"Lost hand did not finish fading",3);
                driver.leftTracked=true;await Until(()=>first.Target.leftTracked&&first.LeftVisibility>0,"Recovered hand did not fade in",5);
                check(first.LeftVisibility<1&&first.ArrivalCount==arrivals,"Hand recovery fades in without replaying the original join teleport");await Until(()=>first.LeftVisibility>.99f,"Hand did not finish recovering",3);
                senders[0].running=false;await Until(()=>!first.Fresh&&first.HeadVisibility<1,"Stale avatar remained logically tracked",3);
                check(first.HeadVisibility>0&&first.HeadVisibility<1,"Stale pose is invalid immediately while the last rendered body fades out briefly");
                await Until(()=>first.HeadVisibility==0&&!first.skeleton.headSkin.enabled&&!first.nameTag.gameObject.activeSelf,"Stale head, outfit and ID did not retire",3);
                senders[0].running=true;await Until(()=>first.Fresh&&first.HeadVisibility>0,"New authenticated pose did not recover",5);
                check(first.HeadVisibility<1&&first.ArrivalCount==arrivals,"Pose-stream recovery fades from a fresh sample without restarting arrival, seat tint or appearance");await Until(()=>first.HeadVisibility>.99f,"Recovered avatar did not settle",3);
                first.skeleton.headSkin.GetPropertyBlock(block);check(block.GetFloat("_SpawnProgress")>=.999f&&block.GetFloat("_TrackingVisibility")>=.999f&&first.Assembly.Recipe.Key==driver.appearance.Key,"Tracking fades preserve completed arrival and the synchronized custom appearance");
                s.progress.data.uiReduceMotion=true;await Frames(3);driver.rightTracked=false;await Until(()=>!first.Target.rightTracked,"Reduced-motion pose did not arrive",5);await Frames(1);
                check(first.RightVisibility==0&&first.HeadVisibility>.99f,"Reduced motion removes tracking transitions while preserving independently tracked body parts");
                driver.rightTracked=true;s.progress.data.uiReduceMotion=false;
                var arrived=peers.ToDictionary(p=>p.ClientId,p=>presence.Avatars[p.ClientId].ArrivalCount);
                string preset=XRAvatarCatalog.Active.entries.First(e=>e.id!="crew"&&e.prefab).id;
                foreach(var sender in senders){sender.pose.customAvatar=false;sender.pose.appearance=null;sender.pose.avatarId=preset;}
                await Until(()=>peers.All(p=>presence.Avatars.TryGetValue(p.ClientId,out var a)&&a.appearanceId==preset&&a.Fresh),"Concurrent async avatar replacements did not finish",15);
                check(peers.All(p=>presence.Avatars[p.ClientId].ArrivalCount==arrived[p.ClientId]),"Three concurrent asynchronous avatar replacements preserve arrival counts instead of replaying the join effect");
                var shader=UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/JunkyardRocketClub/Shaders/SidekickAvatar.shader");check(shader&&shader.isSupported&&!UnityEditor.ShaderUtil.ShaderHasError(shader),"The tracked-visibility shader compiles with original arrival, depth and lighting paths intact");
            }
            finally
            {
                away();ui.ClosePopover();foreach(var sender in senders)sender.Dispose();foreach(var f in audio)f.Dispose();if(audioRoot)UnityEngine.Object.DestroyImmediate(audioRoot);
                voice.SetMuted(true);voice.SetDeafened(false);foreach(var peer in peers){if(peer){await peer.LeaveRoom();UnityEngine.Object.DestroyImmediate(peer.gameObject);}}
                if(friends.Active)friends.Leave();await Frames(4);atmosphere.SendMessage("OnApplicationFocus",parkFocused);voice.CaptureAllowed=capture;s.progress.data.muted=muted;s.progress.data.uiReduceMotion=reduced;s.feedback.soundVolume=volume;
                if(hadMute)PlayerPrefs.SetInt("JRC.XR.VoiceMuted",savedMute);else PlayerPrefs.DeleteKey("JRC.XR.VoiceMuted");PlayerPrefs.Save();
            }
        }
    }
}
#endif
