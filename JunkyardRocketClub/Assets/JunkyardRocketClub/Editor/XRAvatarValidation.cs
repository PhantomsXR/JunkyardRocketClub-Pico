#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub.Editor
{
    public sealed class XRAvatarValidationSender:IDisposable
    {
        public HeightLanSession network;public XRTabletopPose pose;public bool running=true;public int sequence;bool sending;float at;
        public XRAvatarValidationSender(HeightLanSession net,XRTabletopPose sample){network=net;pose=sample;EditorApplication.update+=Update;}
        public void Dispose(){running=false;EditorApplication.update-=Update;}
        async void Update()
        {
            if(!running||sending||!network.Connected||Time.unscaledTime<at)return;at=Time.unscaledTime+.11f;sending=true;
            try{var copy=JsonUtility.FromJson<XRTabletopPose>(JsonUtility.ToJson(pose));copy.sequence=++sequence;await network.SendTabletopPose(copy);}finally{sending=false;}
        }
    }
    public static partial class XRHologramEditor
    {
        sealed class AvatarFixtureSource:IXRAvatarPoseSource
        {
            public XRTabletopPose sample;
            public XRTabletopPose Read(Transform reference,int sequence){var copy=JsonUtility.FromJson<XRTabletopPose>(JsonUtility.ToJson(sample));copy.sequence=sequence;return copy;}
        }
        static async Task VerifyXRAvatars(WorkshopSession s,XRToolkitWorkshopUI ui,XRPokeInteractor poke,Action<Vector3> move,Action away,Action<bool,string> check)
        {
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRAvatarSystem"));Directory.CreateDirectory(folder);
            var table=s.Tabletop;var presence=table.GetComponent<XRTabletopPresence>();var arena=table.Layout.GetComponent<XRSharedArenaLayout>();var rig=s.rig;
            bool oldCapture=presence.Voice.CaptureAllowed;presence.Voice.CaptureAllowed=false;
            var oldSource=presence.PoseSource;var oldTracking=rig.NativePresentation.TrackingSource;bool controllerActive=rig.NativeLeft.gameObject.activeSelf;
            var peers=new List<HeightLanSession>();var senders=new List<XRAvatarValidationSender>();GameObject reference=null;
            bool hadAvatar=PlayerPrefs.HasKey(XRAvatarSelection.PreferenceKey);string storedAvatar=PlayerPrefs.GetString(XRAvatarSelection.PreferenceKey,"");
            bool hadRecipe=PlayerPrefs.HasKey(XRAvatarSelection.RecipeKey);string storedRecipe=PlayerPrefs.GetString(XRAvatarSelection.RecipeKey,"");PlayerPrefs.DeleteKey(XRAvatarSelection.RecipeKey);
            var neutral=new Vector3[26];XRAvatarHand.Neutral(true,neutral);var decoded=new Vector3[26];int mask=XRAvatarHandCodec.AllJoints;
            string packed=XRAvatarHandCodec.Encode(neutral,mask);
            XRTabletopPose Sample()=>new XRTabletopPose{reference=1,headTracked=true,leftTracked=true,rightTracked=true,head=new Vector3(0,.62f,-.40f),headRotation=Quaternion.Euler(8,0,0),left=new Vector3(-.22f,.17f,-.08f),right=new Vector3(.22f,.17f,-.08f),leftJoints=packed,rightJoints=XRAvatarHandCodec.Encode(Right(),mask),leftJointMask=mask,rightJointMask=mask};
            Vector3[] Right(){var points=new Vector3[26];XRAvatarHand.Neutral(false,points);return points;}
            async Task Raw(HeightLanSession net,HeightLanMessage message)
            {await (Task)typeof(HeightLanSession).GetMethod("SafeSend",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(net,new object[]{message});}
            async Task Tap(string id)
            {
                await Until(()=>ui.Buttons.TryGetValue(id,out var b)&&ui.IsReady(b)&&b.panel!=null&&b.layout.width>0,"Avatar fixture UI button unavailable: "+id,5);await Frames(5);
                var scroll=ui.Buttons[id].GetFirstAncestorOfType<ScrollView>();if(scroll!=null){scroll.ScrollTo(ui.Buttons[id]);await Frames(5);}
                var surface=ui.Surfaces.First(p=>p.Root.Contains(ui.Buttons[id]));var point=ui.ButtonWorldPoint(id);var normal=-surface.Transform.forward;int count=ui.Clicks.GetValueOrDefault(id);
                int downs=ui.PointerDownCount;var events=new List<string>();ui.Buttons[id].RegisterCallback<PointerDownEvent>(e=>events.Add("down "+e.pointerId),TrickleDown.TrickleDown);ui.Buttons[id].RegisterCallback<PointerUpEvent>(e=>events.Add("up "+e.pointerId));
                // Match the established full native UI fixture: a fresh hover, a
                // complete contact, then a physical withdrawal (never click retries).
                away();await Frames(8);move(point+normal*.075f);await Frames(24);
                for(int i=0;i<=18;i++){move(point+normal*Mathf.Lerp(.06f,-.011f,i/18f));await Frames(2);}
                for(int i=1;i<=18;i++){move(point+normal*Mathf.Lerp(-.011f,.075f,i/18f));await Frames(2);}away();await Frames(8);
                File.WriteAllText(Path.Combine(folder,"last-avatar-tap.txt"),id+" actions="+(ui.Clicks.GetValueOrDefault(id)-count)+" downs="+(ui.PointerDownCount-downs)+" ready="+surface.InputReady+" point="+point+" button="+ui.Buttons.GetValueOrDefault(id)?.worldBound+"\n"+string.Join("\n",events));
                check(ui.Clicks.GetValueOrDefault(id)==count+1,"Remote avatars do not steal native fingertip input from "+id);
            }
            try
            {
                away();ui.ClosePopover();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));await Frames(10);
                var catalog=XRAvatarCatalog.Active;
                check(catalog&&catalog.entries.Length>=6&&catalog.entries.Select(e=>e.id).Distinct().Count()==catalog.entries.Length&&catalog.entries.All(e=>e.prefab&&e.portrait&&e.thumbnail&&e.prefab.GetComponent<XRTabletopAvatar>().skeleton),"Selectable avatar catalogue contains six unique, complete skinned characters, portraits and face thumbnails");
                check(catalog.entries.Select(e=>e.prefab.GetComponent<XRTabletopAvatar>().skeleton.headSkin.sharedMesh).Distinct().Count()>=4,"Character choices use different actual head geometry rather than recoloured copies");
                var oversized=Sample();oversized.avatarId=new string('a',33);var unsafeId=Sample();unsafeId.avatarId="../fox";
                check(!oversized.Valid()&&!unsafeId.Valid()&&catalog.Resolve("missing-character")==catalog.entries[0],"Malformed cosmetic IDs are rejected and unknown bounded IDs resolve to the safe default");
                check(!XRAvatarSelection.Select("missing-character"),"Unknown cosmetic choices cannot overwrite the stored selection");
                await Tap("dock-menu");await Tap("avatar-open");await Frames(8);var picker=ui.Popup;var view=s.rig.view.transform;var position=view.InverseTransformPoint(picker.Transform.position);
                check(picker.Root.name=="avatar-picker"&&Mathf.Abs(position.x)<.002f&&Mathf.Abs(position.y)<.002f&&Mathf.Abs(position.z-.42f)<.002f,"The avatar picker opens centered in the existing world-anchored MR window");
                var viewport=picker.Root.Q<ScrollView>("avatar-list").contentViewport.worldBound;
                check(catalog.entries.All(e=>{var bounds=ui.Buttons["avatar-choice-"+e.id].worldBound;return bounds.yMin>=viewport.yMin-1&&bounds.yMax<=viewport.yMax+1&&bounds.xMin>=viewport.xMin-1&&bounds.xMax<=viewport.xMax+1;}),"All six avatar choice capsules fit the visible reading area without clipping or footer overlap");
                check(catalog.entries.All(e=>{var b=ui.Buttons["avatar-choice-"+e.id];return Mathf.Abs(b.resolvedStyle.borderTopLeftRadius-Mathf.Min(b.layout.width,b.layout.height)*.5f)<1;}),"Avatar choices retain the approved capsule shape and matching selection silhouette");
                var headPosition=view.position;var windowPose=new Pose(picker.Transform.position,picker.Transform.rotation);view.position+=Vector3.right*.08f;await Frames(6);
                check(Vector3.Distance(picker.Transform.position,windowPose.position)<.0001f&&Quaternion.Angle(picker.Transform.rotation,windowPose.rotation)<.01f&&Mathf.Abs(Mathf.DeltaAngle(picker.Transform.eulerAngles.z,0))<.01f,"Avatar picker stays world-anchored without roll when the user moves their head");view.position=headPosition;
                string beforePreview=XRAvatarSelection.Id;
                foreach(var entry in catalog.entries)
                {
                    await Tap("avatar-choice-"+entry.id);
                    check(ui.Popup==picker&&picker.Root.Q<Image>("avatar-preview-image").image==entry.portrait&&picker.Root.Q<Label>("avatar-preview-title").text==entry.title&&XRAvatarSelection.Id==beforePreview,"Native fingertip previews "+entry.id+" without saving or moving the window");
                }
                CaptureUsabilityDetail(s,"avatar-picker",picker.Transform.position,-picker.Transform.forward*.43f,folder,60);
                await Tap("avatar-cancel");check(XRAvatarSelection.Id==beforePreview,"Cancelling avatar preview leaves the previously saved character unchanged");
                ui.OpenAvatars();await Tap("avatar-choice-nova");await Tap("avatar-apply");
                check(XRAvatarSelection.Id=="nova"&&PlayerPrefs.GetString(XRAvatarSelection.PreferenceKey)=="nova"&&presence.Capture().avatarId=="nova","Confirming a character saves the preference and includes its ID in captured XR poses");
                ui.OpenAvatars();await Frames(8);check(ui.Buttons["avatar-choice-nova"].ClassListContains("selected"),"Reopening the picker restores the saved character selection");ui.ClosePopover();XRAvatarSelection.Select(catalog.entries[0].id);
                await VerifyAvatarBuilderUI(s,ui,presence,Tap,check);
                check(packed.Length==208&&XRAvatarHandCodec.Decode(packed,mask,decoded),"Twenty-six hand joints fit in a 208-character packed payload");
                check(neutral.Zip(decoded,(a,b)=>Vector3.Distance(a,b)).Max()<.0009f,"Packed finger positions round-trip with sub-millimetre quantization error");
                check(!XRAvatarHandCodec.Decode("bad",mask)&&!XRAvatarHandCodec.Decode(packed,int.MaxValue)&&!XRAvatarHandCodec.Decode(packed[..204],mask),"Malformed, oversized-mask and truncated hand data are rejected without throwing");
                var invalid=Sample();invalid.leftJoints="bad";check(!invalid.Valid(),"Malformed skeleton data cannot pass pose validation");invalid=Sample();invalid.leftRotation=new Quaternion(0,0,0,0);check(!invalid.Valid(),"Invalid wrist rotations are rejected");
                invalid=Sample();invalid.head.x=float.NaN;check(!invalid.Valid(),"Non-finite head coordinates are rejected");
                check(new XRTabletopPose{sequence=1,headTracked=true,head=Vector3.up*1.6f}.Valid(),"Legacy head-and-hand pose packets remain compatible");
                reference=new GameObject("Avatar reference fixture");reference.transform.SetPositionAndRotation(table.Layout.assemblyAnchor.position+new Vector3(.2f,.15f,-.1f),Quaternion.Euler(0,43,0));
                rig.NativeLeft.gameObject.SetActive(true);rig.NativePresentation.TrackingSource=new TrackingFixture{state=new XRLocalTrackingState{focused=true,leftController=true}};
                var native=new XRNativeAvatarPoseSource(rig);var capture=native.Read(reference.transform,7);
                check(capture.reference==1&&capture.leftTracked&&capture.leftController&&Vector3.Distance(reference.transform.TransformPoint(capture.left),rig.NativeLeft.position)<.00001f&&Quaternion.Angle(reference.transform.rotation*capture.leftRotation,rig.NativeLeft.rotation)<.001f,"Native controller capture preserves world pose across table translation, yaw and height offsets");
                rig.NativePresentation.TrackingSource=new TrackingFixture{state=new XRLocalTrackingState{focused=false,leftController=true,leftHand=true}};capture=native.Read(reference.transform,8);
                check(!capture.headTracked&&!capture.leftTracked&&!capture.rightTracked,"Loss of focus sends an explicitly untracked pose");
                rig.NativePresentation.TrackingSource=oldTracking;rig.NativeLeft.gameObject.SetActive(controllerActive);rig.NativePresentation.RefreshNow();
                presence.PoseSource=new AvatarFixtureSource{sample=Sample()};
                await s.heightWorkshop.Friends.Enter(true,null,"XR 主机",null,HeightMatchMode.HeightChallenge);var net=s.heightWorkshop.Friends.Network;var invite=new Uri(net.Invite);string room=net.State.roomId;
                for(int i=0;i<3;i++)
                {
                    var peer=new GameObject("Avatar TLS peer "+i).AddComponent<HeightLanSession>();peers.Add(peer);peer.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);
                    await peer.Join(HeightLanSession.MakeInvite("127.0.0.1",invite.Port,invite.AbsolutePath.Trim('/')),"XR 玩家 "+(i+2));await Until(()=>peer.Connected,"Avatar peer did not connect");
                    await Until(()=>presence.Avatars.ContainsKey(peer.ClientId)&&arena.PlayerCount==i+2,"Pending avatar seat did not appear");await Frames(3);
                    var pending=presence.Avatars[peer.ClientId];int pendingSeat=net.State.members.First(m=>m.id==peer.ClientId).seat;var station=arena.workstations[arena.SlotForSeat(pendingSeat)];
                    check(!pending.head.gameObject.activeSelf&&!pending.nameTag.gameObject.activeSelf,"A member without an XR pose has no invented body or floating head label");
                    var sender=new XRAvatarValidationSender(peer,Sample());senders.Add(sender);
                    await Until(()=>net.State.members.Count==i+2&&arena.PlayerCount==i+2&&presence.AvatarCount==i+1&&net.TryGetTabletopPose(peer.ClientId,out _),"Avatar roster did not update");await Frames(12);
                    check(presence.AvatarCount==i+1&&!presence.Avatars.ContainsKey(net.ClientId),"A "+(i+2)+"-player room creates only its "+(i+1)+" remote avatars");
                    var avatar=presence.Avatars[peer.ClientId];var member=net.State.members.First(p=>p.id==peer.ClientId);int slot=arena.SlotForSeat(member.seat);
                    check(Vector3.Distance(avatar.transform.position,arena.workstations[slot].position)<.001f&&Quaternion.Angle(avatar.transform.rotation,table.Layout.playSpaceAnchor.rotation*arena.SeatRotation(slot))<.01f,"Remote avatar uses the correct live workstation and orientation for "+(i+2)+" players");
                    check(avatar.Fresh&&avatar.head.gameObject.activeInHierarchy&&Vector3.Distance(avatar.head.position,avatar.transform.TransformPoint(sender.pose.head))<.003f,"Remote head height is relative to the peer's table rather than its physical floor");
                    check(avatar.leftFingers.JointMask==mask&&avatar.rightFingers.JointMask==mask&&avatar.leftHand.gameObject.activeSelf&&avatar.rightHand.gameObject.activeSelf,"Both tracked hands and all finger joints render for peer "+(i+2));
                    check(avatar.GetComponentsInChildren<Collider>(true).Length==0&&avatar.GetComponentsInChildren<XRBaseInteractable>(true).Length==0,"Peer "+(i+2)+" avatar adds no physics collider or interaction hotspot");
                    check(avatar.nameTag.text.Contains(member.name)&&avatar.nameTag.text.Contains(member.id.Substring(0,8).ToUpperInvariant())&&avatar.UserId==member.id&&!avatar.nameTag.richText&&Vector3.Distance(avatar.transform.lossyScale,Vector3.one)<.001f,"Head label contains the authenticated nickname and short room ID at human scale");
                    avatar.nameTag.ForceMeshUpdate();check(avatar.nameTag.textInfo.characterInfo.Take(avatar.nameTag.textInfo.characterCount).Count(c=>c.isVisible)>=12&&avatar.nameTag.bounds.size.y>.015f,"Head nickname and ID generate visible glyph geometry within the label rectangle");
                    check(Vector3.Distance(avatar.nameTag.transform.position,avatar.head.position+Vector3.up*.29f)<.001f&&Mathf.Abs(Mathf.DeltaAngle(avatar.nameTag.transform.eulerAngles.z,0))<.01f,"Remote ID follows the head above the avatar and faces the local viewer without roll");
                    await Until(()=>avatar.ArrivalProgress>=1,"Avatar arrival reveal did not finish");check(avatar.ArrivalCount==1&&avatar.ArrivalProgress>=1,"A remote player receives exactly one completed arrival reveal on first tracked appearance");
                    var properties=new MaterialPropertyBlock();avatar.seatTint[0].GetPropertyBlock(properties);check(properties.GetColor("_BaseColor")==XRSharedArenaLayout.SeatColors[member.seat-1],"Avatar jacket matches the member's seat colour");
                    if(avatar.skeleton)
                    {
                        var skin=avatar.skeleton;
                        check(skin.Skins.Count()==6&&skin.Skins.All(r=>r.enabled&&r.sharedMesh&&r.sharedMesh.vertexCount>0&&r.sharedMaterial.shader.name=="JunkyardRocketClub/XR/SidekickAvatar"),"Peer "+(i+2)+" uses the six real Sidekick skinned mesh sections with the MR shader");
                        check(skin.leftDigits.Length==15&&skin.rightDigits.Length==15&&Vector3.Distance(skin.leftWrist.position,avatar.leftHand.position)<.001f&&Vector3.Distance(skin.rightWrist.position,avatar.rightHand.position)<.001f,"Sidekick wrists align to tracked hands and retain all thirty finger bones");
                        check(Vector3.Distance(skin.headBone.TransformPoint(skin.eyeOffset),avatar.head.position)<.001f,"Sidekick eyes align to the remote headset position");
                        check(avatar.GetComponentsInChildren<Animator>(true).Length==0&&avatar.GetComponentsInChildren<MeshFilter>(true).All(m=>m.transform.IsChildOf(avatar.nameTag.transform)),"Sidekick presentation has no competing Animator or placeholder primitive mesh");
                    }
                    CaptureUsabilityDetail(s,"room-"+(i+2)+"-players",arena.Center+Vector3.up*.30f,table.Layout.playSpaceAnchor.rotation*new Vector3(2.7f,2.0f,-2.7f),folder,60);
                }
                await VerifyRoomVoice(s,ui,presence,net,peers,Tap,check);
                await Until(()=>peers.All(p=>p.TryGetTabletopPose(net.ClientId,out _)),"Host avatar was not relayed to every peer");check(true,"The host's captured XR pose traverses the same authenticated relay as all other players");
                var legacy=Sample();legacy.reference=0;legacy.head=new Vector3(0,1.6f,0);legacy.left=new Vector3(-.2f,1.2f,.3f);legacy.right=new Vector3(.2f,1.2f,.3f);legacy.leftJoints=legacy.rightJoints=null;legacy.leftJointMask=legacy.rightJointMask=0;senders[1].pose=legacy;
                await Until(()=>net.TabletopPoses[peers[1].ClientId].reference==0,"Legacy pose was not relayed");await Frames(12);var legacyAvatar=presence.Avatars[peers[1].ClientId];
                check(Mathf.Abs(legacyAvatar.transform.position.y)<.001f&&Mathf.Abs(legacyAvatar.head.position.y-1.6f)<.003f&&legacyAvatar.leftHand.gameObject.activeSelf,"A legacy floor-space pose still traverses TLS and renders without the new table-height offset");
                senders[1].pose=Sample();await Until(()=>net.TabletopPoses[peers[1].ClientId].reference==1,"Table-relative pose did not resume");await Frames(12);
                check(Vector3.Distance(legacyAvatar.head.position,legacyAvatar.transform.TransformPoint(senders[1].pose.head))<.003f,"The versioned table-relative stream restores the correct station-space pose after a legacy stream");
                foreach(var entry in catalog.entries)
                {
                    senders[1].pose.avatarId=entry.id;
                    await Until(()=>presence.Avatars.TryGetValue(peers[1].ClientId,out var a)&&a.appearanceId==entry.id&&a.Fresh,"Selected avatar did not arrive: "+entry.id);await Frames(12);
                    var chosen=presence.Avatars[peers[1].ClientId];var expected=entry.prefab.GetComponent<XRTabletopAvatar>();
                    check(chosen.skeleton.headSkin.sharedMesh==expected.skeleton.headSkin.sharedMesh&&chosen.skeleton.bodySkin.sharedMesh==expected.skeleton.bodySkin.sharedMesh&&chosen.leftFingers.JointMask==mask&&Vector3.Distance(chosen.skeleton.leftWrist.position,chosen.leftHand.position)<.001f,"Authenticated pose relay applies "+entry.id+" while preserving the member's hand and finger tracking");
                    check(presence.AvatarCount==3&&chosen.GetComponentsInChildren<Collider>(true).Length==0&&chosen.skeleton.Skins.All(r=>r.enabled),"Live character replacement keeps exactly three collider-free remote avatars");
                    CaptureUsabilityDetail(s,"live-"+entry.id,chosen.transform.TransformPoint(new Vector3(0,.35f,-.23f)),chosen.transform.rotation*new Vector3(.50f,.25f,1.30f),folder,45);
                }
                senders[1].pose.avatarId="unknown-avatar";await Until(()=>presence.Avatars[peers[1].ClientId].appearanceId==catalog.entries[0].id,"Unknown remote avatar ID did not fall back safely");check(true,"An unknown remote character ID displays the bundled default without loading arbitrary assets");senders[1].pose.avatarId=null;
                await VerifyAvatarBuilderNetwork(s,presence,net,peers,senders,check);
                await Tap("dock-menu");await Tap("dock-materials");ui.ClosePopover();
                var first=presence.Avatars[peers[0].ClientId];var send=senders[0];var driver=send.pose;
                CaptureUsabilityDetail(s,"default-avatar",first.transform.TransformPoint(new Vector3(0,.33f,-.23f)),first.transform.rotation*new Vector3(.72f,.25f,1.05f),folder,45);
                if(first.skeleton)
                {
                    var member=net.State.members.First(m=>m.id==peers[0].ClientId);
                    for(int seat=0;seat<4;seat++)
                    {
                        first.Identity(member.name,XRSharedArenaLayout.SeatColors[seat]);
                        check(first.skeleton.Skins.Skip(1).All(r=>r.sharedMaterial==first.skeleton.seatMaterials[seat])&&first.skeleton.headSkin.sharedMaterial==first.skeleton.headMaterial,"Seat "+(seat+1)+" selects its clothing appearance and preserves the original face atlas");
                        CaptureUsabilityDetail(s,"seat-"+(seat+1),first.transform.TransformPoint(new Vector3(0,.33f,-.23f)),first.transform.rotation*new Vector3(0,.25f,1.25f),folder,45);
                    }
                    first.Identity(member.name,XRSharedArenaLayout.SeatColors[member.seat-1]);await Frames(2);
                }
                var indexBefore=first.skeleton?first.skeleton.leftDigits[4].localRotation:Quaternion.identity;
                Vector3[] bakedBefore=null;
                if(first.skeleton){var baked=new Mesh();first.skeleton.leftHandSkin.BakeMesh(baked);bakedBefore=baked.vertices;UnityEngine.Object.Destroy(baked);}
                var curled=(Vector3[])neutral.Clone();for(int f=1;f<5;f++)for(int j=0;j<3;j++)curled[8+(f-1)*5+j]=new Vector3(neutral[7+(f-1)*5].x,-.015f-j*.009f,.06f-j*.012f);
                driver.leftJoints=XRAvatarHandCodec.Encode(curled,mask);await Until(()=>net.TabletopPoses[peers[0].ClientId].leftJoints==driver.leftJoints,"Finger gesture did not relay");await Frames(14);
                check(Vector3.Distance(first.leftFingers.JointPosition(10),curled[10])<.002f&&Vector3.Distance(first.leftFingers.JointPosition(10),neutral[10])>.04f,"Remote finger geometry follows a changed gesture rather than a static hand pose");
                if(first.skeleton)
                {
                    var baked=new Mesh();first.skeleton.leftHandSkin.BakeMesh(baked);
                    check(Quaternion.Angle(indexBefore,first.skeleton.leftDigits[4].localRotation)>10&&baked.vertices.Zip(bakedBefore,(a,b)=>Vector3.Distance(a,b)).Max()>.01f,"Relayed finger curls rotate actual Sidekick bones and deform the skinned glove");UnityEngine.Object.Destroy(baked);
                }
                CaptureUsabilityDetail(s,"finger-gesture",first.leftHand.position,first.transform.rotation*new Vector3(.11f,.15f,.23f),folder,50);
                driver.leftTracked=false;driver.leftJointMask=0;driver.leftJoints=null;await Until(()=>!first.leftHand.gameObject.activeSelf,"Lost left hand remained visible");
                check(first.head.gameObject.activeSelf&&first.rightHand.gameObject.activeSelf&&(first.skeleton?!first.skeleton.leftArmSkin.enabled&&!first.skeleton.leftHandSkin.enabled:!first.leftUpperArm.gameObject.activeSelf),"Independent left-hand tracking loss hides its hand and arm without hiding the other tracked parts");
                driver.leftTracked=driver.leftController=true;await Until(()=>first.leftFingers.controller.gameObject.activeSelf,"Controller proxy did not appear");
                check(first.skeleton?first.leftFingers.skeletonOnly&&first.skeleton.leftHandSkin.enabled&&first.leftHand.GetComponentsInChildren<Renderer>().Length==0:!first.leftFingers.palm.gameObject.activeSelf&&!first.leftFingers.fingers.gameObject.activeSelf,"Switching to a controller does not leave a duplicate tracked hand");
                driver.leftController=false;driver.leftJoints=packed;driver.leftJointMask=mask;await Until(()=>first.leftFingers.palm.gameObject.activeSelf&&!first.leftFingers.controller.gameObject.activeSelf,"Hand tracking did not resume");
                send.running=false;await Task.Delay(200);int sequence=send.sequence+100;var forged=Sample();forged.sequence=sequence;forged.head.x=.123f;
                check(forged.Valid()&&peers[0].Connected,"The authenticated identity test uses a valid pose on a live connection");
                // An accepted pose can intentionally be dropped for a busy recipient.
                // Retrying that same sequence cannot relay it: the server already saw it.
                // Like the live 10 Hz stream, each retry must be a fresh sample.
                int firstSequence=sequence;
                bool Arrived()=>net.TabletopPoses.TryGetValue(peers[0].ClientId,out var received)&&received.sequence>=firstSequence&&Mathf.Abs(received.head.x-.123f)<.001f;
                for(int attempt=0;attempt<20&&!Arrived();attempt++)
                {forged.sequence=firstSequence+attempt;await Raw(peers[0],new HeightLanMessage{type="xr-tabletop-pose-v1",playerId=peers[1].ClientId,poseEpoch=int.MaxValue,pose=forged});await Task.Delay(150);}
                await Until(Arrived,"Authenticated pose did not arrive");sequence=net.TabletopPoses[peers[0].ClientId].sequence;forged.sequence=sequence;
                check(Mathf.Abs(net.TabletopPoses[peers[1].ClientId].head.x)<.001f,"A forged player ID and epoch cannot move another member's avatar");
                forged.sequence--;forged.head.x=.4f;await Raw(peers[0],new HeightLanMessage{type="xr-tabletop-pose-v1",pose=forged});await Task.Delay(200);
                check(net.TabletopPoses[peers[0].ClientId].sequence==sequence,"Out-of-order pose packets cannot rewind an avatar");
                forged.sequence=sequence+1;forged.leftJoints="bad";await Raw(peers[0],new HeightLanMessage{type="xr-tabletop-pose-v1",pose=forged});await Task.Delay(200);
                check(net.TabletopPoses[peers[0].ClientId].sequence==sequence&&peers[0].Connected,"Malformed hand packets are ignored without disconnecting a valid room member");
                await Until(()=>!first.Fresh&&!first.head.gameObject.activeSelf&&!first.rightHand.gameObject.activeSelf,"Stale avatar did not hide",3);check(true,"Missing pose updates hide the avatar instead of freezing a phantom player at the table");
                string id=peers[0].ClientId;var connection=typeof(HeightLanSession).GetField("connection",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(peers[0]);((IDisposable)connection).Dispose();
                await Until(()=>!peers[0].Connected,"Peer did not disconnect");await Until(()=>peers[0].Connected,"Peer did not resume",12);send.sequence=0;send.running=true;
                await Until(()=>first.Fresh&&net.TabletopPoses[id].sequence<sequence,"Resumed peer pose sequence was blocked",5);await Frames(12);
                check(peers[0].ClientId==id&&net.State.roomId==room&&presence.Avatars[id]==first&&first.head.gameObject.activeSelf,"Reconnect keeps the room, seat and avatar instance while accepting a fresh pose sequence");
                await peers[2].LeaveRoom();await Until(()=>presence.AvatarCount==2&&arena.PlayerCount==3&&!net.TabletopPoses.ContainsKey(peers[2].ClientId),"Departed avatar or pose cache was retained");
                check(true,"Leaving removes the remote model and pose cache and restores the three-player layout");
                for(int i=0;i<2;i++){await peers[i].SendCommand("confirm");await Until(()=>!peers[i].CommandPending,"Peer confirmation did not complete");}
                await Until(()=>net.State.members.Where(m=>m.id!=net.ClientId).All(m=>m.confirmed),"Confirmed roster did not arrive");await net.SendCommand("start");await Until(()=>net.State.phase==HeightMatchPhase.Building,"Room did not enter assembly");await Frames(10);
                check(presence.AvatarCount==2&&presence.Avatars.Values.All(a=>a.Fresh&&a.head.gameObject.activeInHierarchy),"Avatars remain tracked when the room advances from the lobby to multiplayer assembly");
                s.heightWorkshop.Friends.Leave();await Until(()=>presence.AvatarCount==0,"Leaving room retained remote avatars");check(true,"Returning to single player removes every remote avatar");await Until(()=>presence.Voice.Network==null&&presence.Voice.Speakers.Count==0&&!presence.Voice.MicrophoneRunning,"Leaving retained room audio or microphone");check(true,"Leaving the room removes all remote audio sources and releases the microphone");
            }
            finally
            {
                presence.Voice.CaptureAllowed=oldCapture;
                if(hadRecipe)PlayerPrefs.SetString(XRAvatarSelection.RecipeKey,storedRecipe);else PlayerPrefs.DeleteKey(XRAvatarSelection.RecipeKey);
                if(hadAvatar)PlayerPrefs.SetString(XRAvatarSelection.PreferenceKey,storedAvatar);else PlayerPrefs.DeleteKey(XRAvatarSelection.PreferenceKey);PlayerPrefs.Save();
                File.WriteAllText(Path.Combine(folder,"network-diagnostics.txt"),(s.heightWorkshop.Friends.Network?.Diagnostics??"Host left room normally")+"\n"+string.Join("\n",peers.Where(p=>p).Select(p=>"peer "+p.ClientId+" connected="+p.Connected+"\n"+p.Diagnostics)));
                foreach(var sender in senders)sender.Dispose();foreach(var peer in peers)if(peer){peer.Dispose();UnityEngine.Object.Destroy(peer.gameObject);}
                if(s.heightWorkshop.Friends.Active)s.heightWorkshop.Friends.Leave();presence.PoseSource=oldSource;rig.NativePresentation.TrackingSource=oldTracking;rig.NativeLeft.gameObject.SetActive(controllerActive);rig.NativePresentation.RefreshNow();away();if(reference)UnityEngine.Object.Destroy(reference);s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));ui.Refresh();
            }
        }
    }
}
#endif
