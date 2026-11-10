using System;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        string UICue(string id)
        {
            if(id=="part-stow")return "ui-stow";
            if(id.StartsWith("room-player-",StringComparison.Ordinal)&&RoomVoice&&rowMode=="room-members")
            {string member=id.Substring("room-player-".Length);return member==Club.Friends.Network.ClientId?(RoomVoice.Muted?"ui-off":"ui-on"):RoomVoice.IsUserMuted(member)?"ui-off":"ui-on";}
            if(id=="room-voice-mute")return RoomVoice&&RoomVoice.Muted?"ui-off":"ui-on";
            if(id=="room-voice-deafen")return RoomVoice&&RoomVoice.Deafened?"ui-off":"ui-on";
            if(id.StartsWith("room-voice-user-mute-",StringComparison.Ordinal))return RoomVoice&&RoomVoice.IsUserMuted(id.Substring("room-voice-user-mute-".Length))?"ui-off":"ui-on";
            if(id.Contains("previous")||id.Contains("next"))return "ui-page";
            if(id.StartsWith("avatar-part-",StringComparison.Ordinal)||id.StartsWith("avatar-choice-",StringComparison.Ordinal))return "ui-swap";
            if(id=="primary"||id.Contains("apply")||id=="confirm")return "ui-apply";
            if(id.Contains("close")||id.Contains("back")||id=="room-voice-back")return "ui-close";
            if(id.Contains("open")||id.StartsWith("dock-",StringComparison.Ordinal))return "ui-open";
            return "tap";
        }
    }
}
