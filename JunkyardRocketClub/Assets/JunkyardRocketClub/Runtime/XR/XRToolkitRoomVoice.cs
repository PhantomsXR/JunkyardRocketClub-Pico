using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        Surface closingRoomVoice;
        XRRoomVoice RoomVoice=>Table.GetComponent<XRTabletopPresence>()?.Voice;
        Button VoiceSwitch(VisualElement parent,string id,string title,System.Action action)
        {
            var button=Button(parent,id,"",action);button.AddToClassList("voice-switch");
            Text(button,id+"-title",title,17).AddToClassList("voice-switch-title");
            var track=new VisualElement{name="switch-track",pickingMode=PickingMode.Ignore};track.AddToClassList("voice-switch-track");button.Add(track);Theme(track,XRUIColorRole.WindowRule,2);
            var thumb=new VisualElement{name="switch-thumb",pickingMode=PickingMode.Ignore};thumb.AddToClassList("voice-switch-thumb");track.Add(thumb);return button;
        }
        void PaintVoiceSwitch(string id,bool on,bool available)
        {
            if(!Buttons.TryGetValue(id,out var button))return;button.SetEnabled(available);button.EnableInClassList("switch-on",on);button.userData=on;
            var track=button.Q("switch-track");var thumb=button.Q("switch-thumb");track.style.backgroundColor=Colour(on?XRUIColorRole.Selected:XRUIColorRole.WindowInput);thumb.style.backgroundColor=Colour(on?XRUIColorRole.SelectedText:XRUIColorRole.WindowControl);thumb.style.left=on?25:3;
        }
        public void OpenRoomVoice()
        {
            if(!RoomMode)return;var voice=RoomVoice;var window=Window("语音设置",320,500);window.Root.name="room-voice";window.TableAligned=true;PlaceRoomPanel(window);
            VoiceSwitch(window.Root,"room-voice-mute","麦克风",()=>{if(voice)voice.SetMuted(!voice.Muted&&voice.CaptureError==null);RefreshRoomVoice();});
            VoiceSwitch(window.Root,"room-voice-deafen","收听",()=>{if(voice)voice.SetDeafened(!voice.Deafened);RefreshRoomVoice();});
            var error=Text(window.Root,"room-voice-status","",16);error.style.display=DisplayStyle.None;
            var retry=Button(window.Root,"room-voice-permission","重试",()=>{if(!voice)return;if(voice.CaptureError!=null)voice.SetMuted(false);else if(voice.Network){voice.Network.EnableVoice(false);voice.Network.EnableVoice(true);}});retry.style.display=DisplayStyle.None;
            Button(window.Root,"room-voice-back","完成",ClosePopover).AddToClassList("footer");RefreshRoomVoice();
        }
        void RefreshRoomVoice()
        {
            if(Popup?.Root.name!="room-voice")return;if(!RoomMode){ClosePopover();return;}var voice=RoomVoice;var net=voice?.Network;
            bool available=net?.Connected==true;
            PaintVoiceSwitch("room-voice-mute",voice&&!voice.Muted&&voice.CaptureError==null,available);
            PaintVoiceSwitch("room-voice-deafen",voice&&!voice.Deafened,available);
            var message=Popup.Root.Q<Label>("room-voice-status");string error=voice?.CaptureError??net?.VoiceError;
            float height=string.IsNullOrEmpty(error)?320:440;
            if(Popup.Size.y!=height)
            {
                Popup.Size=new Vector2(500,height);Popup.Root.style.height=height;Popup.Document.worldSpaceSize=Popup.Size;
                var hit=Popup.Document.GetComponent<BoxCollider>();hit.size=new Vector3(hit.size.x,height/500,hit.size.z);
                Popup.Document.GetComponent<XRToolkitDocumentFilter>()?.ResetContacts();
            }
            message.style.display=string.IsNullOrEmpty(error)?DisplayStyle.None:DisplayStyle.Flex;Set("room-voice-status",error??"");
            if(Buttons.TryGetValue("room-voice-permission",out var retry))retry.style.display=string.IsNullOrEmpty(error)?DisplayStyle.None:DisplayStyle.Flex;

        }
    }
}
