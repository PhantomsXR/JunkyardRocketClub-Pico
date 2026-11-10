using System.Collections.Generic;
using UnityEngine;

namespace JunkyardRocketClub
{
    public sealed partial class FeedbackDirector
    {
        public XRRoomAudioMix RoomMix {get;internal set;}
    }

    // Per-room presentation budget, independent of voice transport and physics.
    // Voice itself and short UI acknowledgements retain their original volume.
    [DefaultExecutionOrder(-20)]
    public sealed class XRRoomAudioMix:MonoBehaviour
    {
        readonly List<XRRecordedFlightAudio> flights=new();
        XRTabletopWorkshop table;XRRoomVoice voice;float speech=1,holdUntil=-1;
        public bool Active=>voice&&voice.Network&&voice.Network.Connected&&voice.Network.State!=null&&voice.Network.State.phase!=Multiplayer.HeightMatchPhase.Closed;
        public float SpeechGain=>Active?speech:1;
        public float LoopGain=>Budget(true,.40f)*SpeechGain;
        public float EventGain=>Budget(false,.65f)*SpeechGain;
        public float AmbienceGain=>SpeechGain*(Active&&LoopDemand>.001f?.7f:1);
        public float LoopDemand {get{float sum=0;foreach(var f in flights)sum+=f.LoopDemand;return sum;}}
        public void Setup(XRTabletopWorkshop owner,XRRoomVoice roomVoice)
        {table=owner;voice=roomVoice;owner.Session.feedback.RoomMix=this;}
        public void Register(XRRecordedFlightAudio flight){if(!flights.Contains(flight))flights.Add(flight);}
        public void Unregister(XRRecordedFlightAudio flight){flights.Remove(flight);Rebalance();}
        float Budget(bool loop,float ceiling)
        {
            if(!Active)return 1;float total=0;
            foreach(var flight in flights)total+=loop?flight.LoopDemand:flight.EventDemand;
            return Mathf.Min(1,ceiling/Mathf.Max(ceiling,total));
        }
        public void Rebalance(){foreach(var flight in flights)flight.ApplyRoomBudget();}
        void Update()
        {
            if(!Active){speech=1;holdUntil=-1;Rebalance();return;}
            if(voice.AnySpeaking)holdUntil=Time.unscaledTime+.15f;
            float target=Time.unscaledTime<holdUntil?.34f:1;
            speech=Mathf.MoveTowards(speech,target,Time.unscaledDeltaTime/(target<speech?.08f:.45f));
            Rebalance();
        }
        void OnDisable(){speech=1;holdUntil=-1;Rebalance();}
        void OnDestroy(){if(table&&table.Session&&table.Session.feedback&&table.Session.feedback.RoomMix==this)table.Session.feedback.RoomMix=null;flights.Clear();}
    }
}
