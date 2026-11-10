#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyAvatarBuilderUI(WorkshopSession session,XRToolkitWorkshopUI ui,XRTabletopPresence presence,Func<string,Task> tap,Action<bool,string> check)
        {
            var parts=XRAvatarParts.Active;
            check(parts&&parts.Choices(XRAvatarParts.Kind.Head).Length==4&&parts.Choices(XRAvatarParts.Kind.Outfit).Length==2&&Enum.GetValues(typeof(XRAvatarParts.Kind)).Cast<XRAvatarParts.Kind>().All(k=>parts.Choices(k).Length>0),"Seven modular categories have actual whitelisted parts and four head fits");
            string before=PlayerPrefs.GetString(XRAvatarSelection.RecipeKey,"");
            ui.OpenAvatars();await tap("avatar-customize");await Frames(8);var window=ui.Popup;var preview=window.Document.GetComponent<XRAvatarBuilderPreview>();
            check(window.Root.name=="avatar-builder"&&preview&&preview.Image.IsCreated()&&preview.Avatar.Assembly.Recipe!=null,"Native fingertip opens the live modular avatar builder");
            int renders=preview.RenderCount;await Frames(20);check(preview.RenderCount==renders&&!preview.Avatar.GetComponentsInChildren<Collider>(true).Any()&&preview.Avatar.GetComponentsInChildren<Renderer>(true).All(r=>r.forceRenderingOff),"Idle preview performs no additional renders or physical interactions and remains isolated from MR");
            async Task Choose(XRAvatarParts.Kind kind,string id){await tap("avatar-tab-"+kind);await tap("avatar-part-"+kind+"-"+id);}
            await Choose(XRAvatarParts.Kind.Head,"h02");await Choose(XRAvatarParts.Kind.Hair,"hair04");await Choose(XRAvatarParts.Kind.Beard,"beard02");await Choose(XRAvatarParts.Kind.Outfit,"knight");await Choose(XRAvatarParts.Kind.Gloves,"flight");await Choose(XRAvatarParts.Kind.Palette,"berry");await tap("avatar-rotate-left");await Frames(8);
            var recipe=preview.Avatar.Assembly.Recipe.Copy();
            check(recipe.head=="h02"&&recipe.hair=="hair04"&&recipe.beard=="beard02"&&recipe.outfit=="knight"&&recipe.gloves=="flight"&&recipe.palette=="berry"&&PlayerPrefs.GetString(XRAvatarSelection.RecipeKey,"")==before,"Independent head, hair, beard, outfit, gloves and palette choices preview without saving");
            var viewport=window.Root.Q<ScrollView>("avatar-parts-list").contentViewport.worldBound;
            check(parts.Choices(XRAvatarParts.Kind.Palette).All(p=>{var bounds=ui.Buttons["avatar-part-Palette-"+p.id].worldBound;return bounds.xMin>=viewport.xMin-1&&bounds.xMax<=viewport.xMax+1&&bounds.yMin>=viewport.yMin-1&&bounds.yMax<=viewport.yMax+1;}),"All palette capsules fit the builder reading area");
            CaptureUsabilityDetail(session,"avatar-builder",window.Transform.position,-window.Transform.forward*.48f,PartsOutput,65);
            await tap("avatar-builder-apply");check(XRAvatarSelection.Recipe?.Key==recipe.Key&&presence.Capture().customAvatar&&presence.Capture().appearance.Key==recipe.Key,"Applying saves the full modular recipe and includes it in captured multiplayer poses");
            ui.OpenAvatarBuilder();await Frames(8);check(ui.Popup.Document.GetComponent<XRAvatarBuilderPreview>().Avatar.Assembly.Recipe.Key==recipe.Key,"Reopening the builder restores every saved part");
            await Choose(XRAvatarParts.Kind.Head,"h04");await tap("avatar-builder-cancel");check(XRAvatarSelection.Recipe.Key==recipe.Key,"Cancelling a changed modular preview preserves the saved recipe");
            XRAvatarSelection.Select("crew");check(XRAvatarSelection.Recipe==null,"Choosing a preset clears the custom recipe without retaining stale parts");
            var invalid=new XRTabletopPose{customAvatar=true,appearance=new XRAvatarRecipe{version=9}};check(!invalid.Valid(),"Unknown modular recipe versions are rejected");invalid.appearance=new XRAvatarRecipe{hair="../external"};check(!invalid.Valid(),"Unsafe remote part identifiers are rejected");
            var legacy=JsonUtility.FromJson<XRTabletopPose>(JsonUtility.ToJson(new XRTabletopPose()));check(legacy.Valid()&&!legacy.customAvatar,"Legacy JSON poses retain preset behavior when no modular recipe is selected");
        }
        static async Task VerifyAvatarBuilderNetwork(WorkshopSession session,XRTabletopPresence presence,HeightLanSession net,List<HeightLanSession> peers,List<XRAvatarValidationSender> senders,Action<bool,string> check)
        {
            var recipe=new XRAvatarRecipe{head="h03",hair="hair04",beard="beard02",outfit="knight",gloves="flight",palette="sage"};var sender=senders[1];var peer=peers[1];string id=peer.ClientId;
            sender.pose.avatarId="crew";sender.pose.customAvatar=true;sender.pose.appearance=recipe.Copy();
            await Until(()=>presence.Avatars.TryGetValue(id,out var a)&&a.Assembly?.Recipe?.Key==recipe.Key,"Modular recipe did not arrive over TLS");await Frames(12);var avatar=presence.Avatars[id];var skeleton=avatar.skeleton;var parts=XRAvatarParts.Active;
            Mesh Expected(XRAvatarParts.Kind kind,string part,int slot)=>parts.Find(kind,part).variants.First(v=>v.head==recipe.head).skins[slot].mesh;
            check(skeleton.headSkin.sharedMesh==Expected(XRAvatarParts.Kind.Head,recipe.head,0)&&skeleton.bodySkin.sharedMesh==Expected(XRAvatarParts.Kind.Outfit,recipe.outfit,0)&&skeleton.leftHandSkin.sharedMesh==Expected(XRAvatarParts.Kind.Gloves,recipe.gloves,0),"Authenticated multiplayer recipe selects independent actual head, outfit and glove geometry");
            var block=new MaterialPropertyBlock();skeleton.bodySkin.GetPropertyBlock(block);check(block.GetColor("_ClothingColor")==parts.Find(XRAvatarParts.Kind.Palette,recipe.palette).colour&&avatar.leftFingers.JointMask==XRAvatarHandCodec.AllJoints&&Vector3.Distance(skeleton.leftWrist.position,avatar.leftHand.position)<.001f,"Custom clothing palette and existing head, hand and finger tracking coexist");
            await Until(()=>peers.Where(p=>p!=peer).All(p=>p.TryGetTabletopPose(id,out var pose)&&pose.customAvatar&&pose.appearance.Key==recipe.Key),"Complete modular recipe did not reach every peer");check(true,"All room peers receive the same complete modular appearance");
            recipe.accessory="fox";sender.pose.appearance=recipe.Copy();await Until(()=>avatar.Assembly.Recipe.Key==recipe.Key,"Live modular headwear change did not arrive");await Frames(8);
            var hair=avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r=>r.name=="Custom avatar · hair");var beard=avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r=>r.name=="Custom avatar · beard");var hat=avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r=>r.name=="Custom avatar · headwear");
            check(presence.Avatars[id]==avatar&&!hair.enabled&&!beard.enabled&&hat.enabled&&avatar.GetComponentsInChildren<Collider>(true).Length==0,"Changing headwear preserves the live avatar instance, hides conflicting hair and beard, and adds no hotspots");
            sender.pose.headTracked=false;await Until(()=>!hat.enabled,"Untracked head retained headwear");check(!skeleton.headSkin.enabled&&skeleton.leftHandSkin.enabled,"Head tracking loss hides custom headwear and face while retaining tracked hands");sender.pose.headTracked=true;
            var connection=typeof(HeightLanSession).GetField("connection",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(peer);((IDisposable)connection).Dispose();await Until(()=>!peer.Connected,"Modular peer did not disconnect");await Until(()=>peer.Connected,"Modular peer did not resume",12);sender.sequence=0;
            await Until(()=>presence.Avatars[id]==avatar&&avatar.Fresh&&avatar.Assembly.Recipe.Key==recipe.Key,"Modular recipe did not restore after reconnect",5);check(true,"Reconnect restores the complete modular recipe, seat and tracked avatar");
            senders[2].Dispose();string departed=peers[2].ClientId;await peers[2].LeaveRoom();await Until(()=>!net.State.members.Any(m=>m.id==departed),"Late join fixture did not leave");UnityEngine.Object.Destroy(peers[2].gameObject);
            var newcomer=new GameObject("Avatar late TLS observer").AddComponent<HeightLanSession>();peers[2]=newcomer;newcomer.Configure(session.shop.catalog,WorkshopAssets.Active.matchWorld);var invite=new Uri(net.Invite);await newcomer.Join(HeightLanSession.MakeInvite("127.0.0.1",invite.Port,invite.AbsolutePath.Trim('/')),"XR 后加入玩家");await Until(()=>newcomer.Connected,"Late modular observer did not connect");newcomer.EnableVoice(true);senders[2]=new XRAvatarValidationSender(newcomer,JsonUtility.FromJson<XRTabletopPose>(JsonUtility.ToJson(senders[0].pose)));
            await Until(()=>peers[2].TryGetTabletopPose(id,out var pose)&&pose.customAvatar&&pose.appearance.Key==recipe.Key,"Late observer did not receive modular appearance");check(true,"A late joining observer receives the current modular appearance without requiring another user edit");
            await Until(()=>newcomer.VoiceConnected,"Late observer voice did not connect",12);var voiceTone=Enumerable.Range(0,HeightVoiceCodec.Samples).Select(i=>.2f*Mathf.Sin(i*.18f)).ToArray();for(int i=0;i<4;i++){await peer.SendVoiceFrame(voiceTone);await Task.Delay(20);}await Until(()=>newcomer.VoiceFramesReceived>0,"Late observer did not receive room voice");check(true,"A late joining room member receives live voice together with the current modular avatar");
            CaptureUsabilityDetail(session,"avatar-builder-multiplayer",avatar.transform.TransformPoint(new Vector3(0,.35f,-.23f)),avatar.transform.rotation*new Vector3(.50f,.25f,1.30f),PartsOutput,45);
            sender.pose.customAvatar=false;sender.pose.appearance=null;await Until(()=>avatar.Assembly.Recipe==null,"Returning to a preset did not remove custom parts");check(skeleton.bodySkin.sharedMesh==XRAvatarCatalog.Active.Resolve("crew").prefab.GetComponent<XRTabletopAvatar>().skeleton.bodySkin.sharedMesh&&!avatar.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r=>r.name.StartsWith("Custom avatar")&&r.enabled),"Switching back to a preset restores its original meshes and removes modular accessories");
        }
    }
}
#endif
