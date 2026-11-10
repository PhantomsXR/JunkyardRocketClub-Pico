using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        Surface memberVoiceTip;Button voiceTipSource,mouseVoiceSource;string voiceTipId;float voiceTipSince;
        public Surface MemberVoiceTooltip=>memberVoiceTip;
        void BindMemberVoiceTooltip(Surface tile,string id)
        {
            var button=Buttons["room-player-"+id];
            button.RegisterCallback<PointerEnterEvent>(e=>{if(e.pointerId<PointerId.trackedPointerIdBase)mouseVoiceSource=button;});
            button.RegisterCallback<PointerLeaveEvent>(_=>{if(mouseVoiceSource==button)mouseVoiceSource=null;});
        }
        void HideMemberVoiceTooltip(){voiceTipSource=null;voiceTipId=null;if(memberVoiceTip!=null)Show(memberVoiceTip,false);}
        void TickMemberVoiceTooltip()
        {
            if(!RoomMode||rowMode!="room-members"||rowChanging||rowEntering||WindowFocused||PopoverOpen){HideMemberVoiceTooltip();return;}
            Button candidate=null;string id=null;float nearest=.07f;
            foreach(var pair in memberTiles)
            {
                var tile=pair.Value;if(!tile.Visible||!tile.InputReady||tile.Closing||!Buttons.TryGetValue("room-player-"+pair.Key,out var button))continue;
                if(S.rig.desktop&&mouseVoiceSource==button){candidate=button;id=pair.Key;break;}
                foreach(var poke in pokes)
                {
                    if(!poke||!poke.isActiveAndEnabled||!S.rig.IsInteractorTracked(poke.transform))continue;
                    var local=tile.Transform.InverseTransformPoint(poke.GetAttachTransform(null).position);float distance=Mathf.Abs(local.z*tile.Transform.lossyScale.z);
                    if(distance>=nearest)continue;
                    var pixels=new Vector2(local.x*500+tile.Size.x*.5f,tile.Size.y*.5f-local.y*500);
                    if(!button.ContainsPoint(tile.Root.ChangeCoordinatesTo(button,pixels)))continue;
                    candidate=button;id=pair.Key;nearest=distance;
                }
            }
            if(candidate==null){HideMemberVoiceTooltip();return;}
            if(candidate!=voiceTipSource){voiceTipSource=candidate;voiceTipId=id;voiceTipSince=Time.unscaledTime;if(memberVoiceTip!=null)Show(memberVoiceTip,false);}
            if(Time.unscaledTime-voiceTipSince<.25f)return;
            ShowMemberVoiceTooltip(candidate,id);
        }
        void ShowMemberVoiceTooltip(Button source,string id)
        {
            if(memberVoiceTip==null)
            {
                memberVoiceTip=NewSurface("member-voice-tip",new Vector2(276,112));memberVoiceTip.Passive=true;memberVoiceTip.Transform.localScale*=.82f;
                memberVoiceTip.Root.AddToClassList("material-tag");memberVoiceTip.Root.AddToClassList("part-approach-tip");TooltipShell(memberVoiceTip,"member-voice-shell");
                Text(memberVoiceTip.Root,"member-voice-title","",19).AddToClassList("tag-title");Text(memberVoiceTip.Root,"member-voice-status","",16,true).AddToClassList("part-approach-action");
                SetInputReady(memberVoiceTip,false);Show(memberVoiceTip,false);
            }
            var member=Club.Friends.Network.State.members.FirstOrDefault(m=>m.id==id);if(member==null){HideMemberVoiceTooltip();return;}
            var status=RoomVoice.MemberStatus(id,member.connected);Set("member-voice-title",member.name);Set("member-voice-status",status.Text);
            Paint(memberVoiceTip.Root.Q("member-voice-status"),status.Warning?XRUIColorRole.PressureWarning:XRUIColorRole.WindowMuted,0);
            var tether=memberVoiceTip.Document.GetComponent<XRToolkitTagTether>();
            if(memberVoiceTip.Root.userData!=source)
            {
                if(tether)tether.Retarget(source);else{tether=memberVoiceTip.Document.gameObject.AddComponent<XRToolkitTagTether>();tether.Setup(this,memberVoiceTip,source,Colour(XRUIColorRole.WindowIcon));}memberVoiceTip.Root.userData=source;
            }
            PositionMaterialTag(memberVoiceTip,source);Show(memberVoiceTip,true);
            memberVoiceTip.Root.style.opacity=S.progress.data.uiReduceMotion?1:Mathf.SmoothStep(0,1,Mathf.Clamp01((Time.unscaledTime-voiceTipSince-.25f)/.10f));
        }
    }
}
