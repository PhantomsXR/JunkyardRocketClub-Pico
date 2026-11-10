#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyUIR07(WorkshopSession s,XRToolkitWorkshopUI ui,Func<string,Task> tap,Action<bool,string> check)
        {
            var nativeTap=tap;tap=async id=>{if(!Application.isFocused){var game=EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));game.Focus();game.Repaint();await Until(()=>Application.isFocused,"Game View must be focused for native finger input",10);}await nativeTap(id);};
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRUIR07"));Directory.CreateDirectory(folder);
            var table=s.Tabletop;var club=s.heightWorkshop;var presence=table.GetComponent<XRTabletopPresence>();
            bool capture=presence.Voice.CaptureAllowed;presence.Voice.CaptureAllowed=false;var source=presence.PoseSource;
            bool hadRecipe=PlayerPrefs.HasKey(XRAvatarSelection.RecipeKey),hadAvatar=PlayerPrefs.HasKey(XRAvatarSelection.PreferenceKey);
            bool hadVoicePreference=PlayerPrefs.HasKey("JRC.XR.VoiceMuted");int voicePreference=PlayerPrefs.GetInt("JRC.XR.VoiceMuted");
            string recipe=PlayerPrefs.GetString(XRAvatarSelection.RecipeKey),avatar=PlayerPrefs.GetString(XRAvatarSelection.PreferenceKey);
            var peers=new List<HeightLanSession>();var senders=new List<XRAvatarValidationSender>();
            try
            {
                ui.ClosePopover();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));await Frames(15);ui.Refresh();
                check(!ui.RoomMode&&ui.Buttons.ContainsKey("points")&&!ui.Buttons.ContainsKey("voice-open"),"Single player shows its wallet and has no voice entry");
                var wallet=ui.Buttons["points"];check(wallet.ClassListContains("wallet-capsule")&&wallet.Q<Label>("points-label")!=null&&ui.Surfaces.First(x=>x.Root.Contains(wallet)).Root.Query<Label>().ToList().Count==1,"Wallet is one capsule with icon and balance and no extra caption");
                await tap("dock-menu");await Until(()=>ui.Buttons.ContainsKey("avatar-open"),"Single menu did not open");
                foreach(string id in new[]{"ranking-open","collection-open","friends-open","avatar-open","goal-open"})check(ui.Buttons.ContainsKey(id),"Single menu retains "+id);
                check(ui.Buttons["friends-open"].parent.Q<Label>().text==ClubLocale.Translate("多人"),"The room-entry label is Multiplayer rather than Friends");
                await tap("dock-materials");await Until(()=>ui.Buttons.ContainsKey("part-B01"),"Bottle catalogue unavailable");await tap("part-B01");
                await VerifyCatalogTagMovement(s,ui,check);ui.ClosePopover();
                var bottle=s.shop.catalog.First(p=>p.id=="B01");check(table.Spatial.Materials.Dispense(bottle),"Fixture creates a physical stock item before avatar editing");await Frames(10);
                var token=table.Spatial.Materials.Tokens.Single();int stock=table.Spatial.Materials.Count;string design=JsonUtility.ToJson(s.CaptureDesign());
                s.progress.data.coins=10000;s.progress.BuyAvatarRecipe(new XRAvatarRecipe());XRAvatarSelection.Save(new XRAvatarRecipe());
                await tap("dock-menu");await tap("avatar-open");await Frames(12);
                check(ui.AvatarEditing&&ui.Popup==null&&ui.AvatarStage.Avatar&&!table.Assembly.DisplayRoot.gameObject.activeSelf,"Avatar editing uses an actual 3D table preview instead of a window and hides the rocket display");
                check(table.Spatial.Materials.Count==stock&&!token.gameObject.activeSelf&&table.Spatial.Materials.PresentationSuspended,"Avatar mode suspends physical stock without consuming or clearing it");
                check(ui.AvatarStage.Avatar.GetComponentsInChildren<Collider>(true).All(c=>!c.enabled)&&!ui.AvatarStage.Avatar.nameTag.gameObject.activeSelf,"The local preview has no active collider or self name label");
                check(Vector3.Distance(ui.AvatarStage.Avatar.skeleton.model.position,ui.AvatarStage.Avatar.head.position)<.6f,"Tabletop skinning scales model/head offsets rather than stretching the body to full-size bones");
                await tap("avatar-tab-Hair");var body=ui.AvatarStage.Avatar.skeleton.bodySkin;string stored=PlayerPrefs.GetString(XRAvatarSelection.RecipeKey);
                await tap("avatar-part-Hair-hair02");check(ui.AvatarStage.Avatar.skeleton.bodySkin==body&&ui.AvatarStage.Avatar.Assembly.Recipe.hair=="hair02","Changing hair preserves the existing torso renderer");
                check(PlayerPrefs.GetString(XRAvatarSelection.RecipeKey)==stored,"Trying avatar parts does not commit the appearance");
                var stageBeforeWallet=ui.AvatarStage;string draftBeforeWallet=stageBeforeWallet.Avatar.Assembly.Recipe.Key;await tap("points");await Frames(12);
                check(ui.AvatarEditing&&ui.AvatarStage==stageBeforeWallet&&ui.Popup!=null,"Opening the wallet preserves the current tabletop preview and draft");ui.ClosePopover();await Frames(10);
                check(ui.AvatarStage==stageBeforeWallet&&ui.AvatarStage.Avatar.Assembly.Recipe.Key==draftBeforeWallet&&PlayerPrefs.GetString(XRAvatarSelection.RecipeKey)==stored,"Closing the wallet restores the unsaved avatar draft without equipping or losing it");
                var changed=ui.AvatarStage.Avatar.Assembly.Recipe.Copy();changed.hair="hair04";ui.AvatarStage.Preview(changed,null);
                check(ui.AvatarStage.Avatar.Assembly.TransitionCount>0&&ui.AvatarStage.Avatar.skeleton.bodySkin==body,"Only replaced avatar geometry starts a shader reveal transition");await Frames(24);
                check(ui.AvatarStage.Avatar.Assembly.TransitionCount==0,"Part reveal transitions release all temporary outgoing meshes");
                CaptureUsabilityDetail(s,"avatar-tabletop",table.Layout.assemblyAnchor.position+Vector3.up*.13f,table.Layout.playSpaceAnchor.rotation*new Vector3(.17f,.20f,-.48f),folder,60);
                await tap("avatar-category");await tap("avatar-tab-Palette");await Frames(8);var categorySurface=ui.Surfaces.First(p=>p.Root.Contains(ui.Buttons["avatar-category"]));var nextSurface=ui.Surfaces.First(p=>p.Root.Contains(ui.Buttons["avatar-next"]));var categoryPose=categorySurface.Transform.position;
                await tap("avatar-next");check(ui.Surfaces.Contains(categorySurface)&&ui.Surfaces.Contains(nextSurface)&&Vector3.Distance(categoryPose,categorySurface.Transform.position)<.0001f,"Avatar paging preserves the same category and paging surfaces and moves only options");
                await tap("dock-menu");await Frames(10);check(!ui.AvatarEditing&&token&&token.gameObject.activeSelf&&table.Spatial.Materials.Count==stock&&JsonUtility.ToJson(s.CaptureDesign())==design,"Leaving avatar editing restores the same rocket and material instances");
                ui.OpenAvatarBuilder();await Frames(24);await tap("avatar-tab-Hair");await tap("avatar-part-Hair-hair02");await tap("primary");
                check(!ui.AvatarEditing&&XRAvatarSelection.Recipe?.hair=="hair02","Applying the table editor saves the complete modular recipe");
                table.Spatial.Materials.Clear();ui.ClosePopover();
                await club.Friends.Enter(true,null,"XR 主机",null,HeightMatchMode.HeightChallenge);await Until(()=>ui.RoomMode&&ui.Buttons.ContainsKey("voice-open"),"Room mode did not replace the dock");await Frames(20);
                check(!ui.Buttons.ContainsKey("points")&&!ui.AvatarEditing,"Room mode removes personal wallet and the local avatar editor");
                if(!ui.MenuExpanded)await tap("dock-menu");await Until(()=>ui.Buttons.ContainsKey("room-members"),"Room menu unavailable");
                foreach(string id in new[]{"ranking-open","collection-open","friends-open","goal-open","avatar-open"})check(!ui.Buttons.ContainsKey(id),"Room mode removes single-player entry "+id);
                check(!ui.AssemblyGoalTip.Visible,"Room mode does not show the personal career objective");
                ui.OpenUtility("points");ui.OpenUtility("avatar-open");ui.OpenAvatarBuilder();check(!ui.AvatarEditing&&ui.Popup?.Root.name!="avatar-picker","Hidden single-player features cannot be opened through their old command paths");
                var net=club.Friends.Network;var invite=new Uri(net.Invite);
                var joints=new Vector3[26];XRAvatarHand.Neutral(true,joints);string left=XRAvatarHandCodec.Encode(joints,XRAvatarHandCodec.AllJoints);XRAvatarHand.Neutral(false,joints);string right=XRAvatarHandCodec.Encode(joints,XRAvatarHandCodec.AllJoints);
                XRTabletopPose Pose()=>new XRTabletopPose{reference=1,headTracked=true,leftTracked=true,rightTracked=true,head=new Vector3(0,.62f,-.40f),left=new Vector3(-.22f,.17f,-.08f),right=new Vector3(.22f,.17f,-.08f),leftJoints=left,rightJoints=right,leftJointMask=XRAvatarHandCodec.AllJoints,rightJointMask=XRAvatarHandCodec.AllJoints};
                presence.PoseSource=new AvatarFixtureSource{sample=Pose()};
                for(int i=0;i<3;i++){var peer=new GameObject("UI R07 peer "+i).AddComponent<HeightLanSession>();peers.Add(peer);peer.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);await peer.Join(HeightLanSession.MakeInvite("127.0.0.1",invite.Port,invite.AbsolutePath.Trim('/')),"XR 玩家 "+(i+2));await Until(()=>peer.Connected,"Room peer failed to connect");senders.Add(new XRAvatarValidationSender(peer,Pose()));}
                await Until(()=>presence.AvatarCount==3&&presence.Avatars.Values.All(a=>a.Fresh),"Three remote avatars did not appear");
                check(!presence.Avatars.ContainsKey(net.ClientId),"A four-player room still has three remote avatars and no tracked local body");
                await VerifyRoomVoice(s,ui,presence,net,peers,tap,check);
                ui.OpenRoomVoice();await Frames(20);check(ui.Buttons["room-voice-mute"].ClassListContains("voice-switch")&&ui.Buttons["room-voice-deafen"].ClassListContains("voice-switch")&&ui.Buttons["room-voice-user-mute-"+peers[0].ClientId].ClassListContains("voice-switch"),"Microphone, hearing and per-member mute use full-row Switch controls");
                var viewport=ui.Popup.Root.Q<ScrollView>("room-voice-members").contentViewport.worldBound;check(peers.All(peer=>{var bounds=ui.Buttons["room-voice-user-mute-"+peer.ClientId].worldBound;return bounds.yMin>=viewport.yMin-1&&bounds.yMax<=viewport.yMax+1;}),"All three remote mute switches fit the voice panel without scrolling");
                check(ui.Popup.Root.Q("room-voice-note")==null&&ui.Buttons["room-voice-permission"].resolvedStyle.display==DisplayStyle.None,"Healthy voice UI contains no explanatory footnote or permanent reconnect button");
                presence.Voice.SetMuted(false);typeof(XRRoomVoice).GetMethod("MicrophoneFailed",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(presence.Voice,new object[]{"麦克风暂不可用"});ui.Refresh();
                check(presence.Voice.Muted&&!presence.Voice.MicrophoneRunning&&(bool)ui.Buttons["room-voice-mute"].userData==false,"A capture failure returns the actual microphone and Switch to off instead of silently recording on a later retry");
                presence.Voice.RequestMicrophone();ui.Refresh();check(ui.Buttons["room-voice-permission"].resolvedStyle.display==DisplayStyle.None&&presence.Voice.Muted,"Clearing a capture error removes retry UI without unmuting the microphone");
                CaptureUsabilityDetail(s,"voice-switches",ui.Popup.Transform.position,-ui.Popup.Transform.forward*.42f,folder,60);ui.ClosePopover();
                await VerifyAvatarBuilderNetwork(s,presence,net,peers,senders,check);
                foreach(var peer in peers){await peer.SendCommand("confirm");await Until(()=>!peer.CommandPending,"Room member did not acknowledge readiness");}
                await Until(()=>ui.Buttons["primary"].enabledInHierarchy,"Host start action did not become available");await tap("primary");await Until(()=>net.State.phase==HeightMatchPhase.Building&&club.Friends.Editing,"Authoritative room did not enter the build stage");await Frames(12);
                check(ui.Buttons["primary"].parent.Q<Label>("primary-label").text==ClubLocale.Translate("提交设计")&&ui.IsReady(ui.Buttons["dock-materials"]),"Room build stage exposes Submit Design and editable materials rather than the solo launch action");
                await tap("dock-materials");await Until(()=>ui.Buttons.Keys.Any(k=>k.StartsWith("part-")),"Room material directory did not open");await tap("primary");await Until(()=>club.Friends.Member.submitted,"Native room submission was not acknowledged");await Frames(10);
                check(!ui.IsReady(ui.Buttons["dock-materials"])&&ui.Surfaces.Where(p=>p.Root.name.StartsWith("part-")).All(p=>!p.Visible),"Submitted designs hide the entire material directory and its physical input targets");
                await tap("primary");await Until(()=>club.Friends.Editing,"Cancel confirmation did not restore room editing");await Frames(10);check(ui.IsReady(ui.Buttons["dock-materials"]),"Cancelling room confirmation restores the material interaction");
                club.Friends.Leave();await Until(()=>!ui.RoomMode&&ui.Buttons.ContainsKey("points"),"Single-player UI did not restore after leaving");await Frames(20);
                check(!ui.Buttons.ContainsKey("voice-open")&&XRAvatarSelection.Recipe?.hair=="hair02","Leaving removes room voice controls and preserves the applied local avatar recipe");
                int events=s.feedback.AudioEventCount;s.feedback.UIAudio("ui-on");await Frames(5);check(s.feedback.AudioEventCount==events+1&&s.feedback.LastAudioClip=="ui-on","UI Switch audio uses one short local feedback event");
                check(!ShaderUtil.ShaderHasError(Shader.Find("JunkyardRocketClub/XR/SidekickAvatar")),"The shared arrival and part-reveal shader compiles without errors");
                File.WriteAllText(Path.Combine(folder,"implementation.json"),"{\"singleAndRoomSeparated\":true,\"tabletopAvatar\":true,\"headsetValidated\":false,\"buildRun\":false}");
            }
            finally
            {
                ui.EndAvatarEditing();ui.ClosePopover();foreach(var sender in senders)sender.Dispose();foreach(var peer in peers)if(peer){await peer.LeaveRoom();UnityEngine.Object.Destroy(peer.gameObject);}if(club.Friends.Active)club.Friends.Leave();presence.PoseSource=source;presence.Voice.CaptureAllowed=capture;
                if(hadRecipe)PlayerPrefs.SetString(XRAvatarSelection.RecipeKey,recipe);else PlayerPrefs.DeleteKey(XRAvatarSelection.RecipeKey);if(hadAvatar)PlayerPrefs.SetString(XRAvatarSelection.PreferenceKey,avatar);else PlayerPrefs.DeleteKey(XRAvatarSelection.PreferenceKey);if(hadVoicePreference)PlayerPrefs.SetInt("JRC.XR.VoiceMuted",voicePreference);else PlayerPrefs.DeleteKey("JRC.XR.VoiceMuted");PlayerPrefs.Save();
            }
        }
    }
}
#endif
