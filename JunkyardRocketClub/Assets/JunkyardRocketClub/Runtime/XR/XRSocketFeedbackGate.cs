namespace JunkyardRocketClub
{
    // Readiness chatter is cosmetic; this never changes native socket capture.
    public sealed class XRSocketFeedbackGate
    {
        object held;bool announced;float outsideAt=-1,next;
        public bool Step(object token,bool ready,float distance,float time)
        {
            if(!ReferenceEquals(held,token)){held=token;announced=false;outsideAt=-1;}
            if(token==null)return false;
            if(ready){outsideAt=-1;if(announced||time<next)return false;announced=true;next=time+.35f;return true;}
            if(distance>XRAssemblySocket.SnapDistance+.015f){if(outsideAt<0)outsideAt=time;if(time-outsideAt>=.18f)announced=false;}
            else outsideAt=-1;
            return false;
        }
    }
}
