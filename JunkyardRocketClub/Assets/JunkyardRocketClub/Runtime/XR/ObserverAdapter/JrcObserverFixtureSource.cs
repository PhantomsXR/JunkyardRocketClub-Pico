#if UNITY_EDITOR
using System;
using UnityEngine;
using XRObserver;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public sealed class JrcObserverFixtureSource:ObserverSceneSource
    {
        public ObserverEntityState[] entities=Array.Empty<ObserverEntityState>();public HeightLanSession network;public ObserverPublisher publisher;
        public JrcObserverWorkstation workstation,roomWorkstation;public RocketPartDefinition[] roomCatalog;string roomStream=Guid.NewGuid().ToString("N");int roomSequence;public bool contributing=true;float next;bool sending;
        public override ObserverEntityState[] CaptureObserverEntities(Pose reference)=>entities;
        async void Update()
        {
            if(!contributing||!network||!publisher||sending||Time.unscaledTime<next)return;next=Time.unscaledTime+.1f;sending=true;
            try
            {
                var frame=publisher.Capture();
                if(roomWorkstation!=null)await network.SendWorkstationScene(JrcObserverContent.WorkstationFrame(network.ClientId,roomStream,roomSequence++,frame.entities,roomCatalog),roomWorkstation);
                if(!network.IsHost)await network.SendSpectatorContribution(frame,workstation);
            }
            finally{sending=false;}
        }
    }
}
#endif
