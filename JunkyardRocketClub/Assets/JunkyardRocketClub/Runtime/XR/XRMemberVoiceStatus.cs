namespace JunkyardRocketClub
{
    public enum XRMemberVoiceState {Offline,Connecting,Muted,PermissionRequired,Unavailable,Paused,Ready,Speaking,Listening,Silenced}
    public readonly struct XRMemberVoiceStatus
    {
        public readonly XRMemberVoiceState State;
        public readonly string Text;
        public XRMemberVoiceStatus(XRMemberVoiceState state,string text){State=state;Text=text;}
        public string Icon=>State==XRMemberVoiceState.Connecting?"clock":State==XRMemberVoiceState.Ready||State==XRMemberVoiceState.Speaking||State==XRMemberVoiceState.Listening?"microphone":"microphone-off";
        public bool Warning=>State==XRMemberVoiceState.PermissionRequired||State==XRMemberVoiceState.Unavailable;
    }
}
