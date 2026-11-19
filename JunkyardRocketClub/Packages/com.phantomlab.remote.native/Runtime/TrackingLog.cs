namespace PhantomLab.Remote.Native
{
    // State transitions include release edges; periodic logs alone miss short pinches.
    internal static class TrackingLog
    {
        public static int State(RemoteTracking t)=>(t.headTracked?1:0)|Hand(t.left)<<1|Hand(t.right)<<5;
        static int Hand(RemoteHand h)=>(h.tracked?1:0)|(h.controller?2:0)|(h.trigger>.5f?4:0)|(h.squeeze>.5f?8:0);
        public static string Describe(RemoteTracking t)=>"seq="+t.sequence+", head="+t.headTracked+", left="+Describe(t.left)+", right="+Describe(t.right);
        static string Describe(RemoteHand h)=>h.tracked+"/"+h.jointMask.ToString("X")+" pinch="+h.trigger.ToString("F2")+" grip="+h.squeeze.ToString("F2")+" aim="+h.aim.position.ToString("F3");
    }
}
