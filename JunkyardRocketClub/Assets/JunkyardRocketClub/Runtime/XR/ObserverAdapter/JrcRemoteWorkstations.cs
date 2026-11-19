using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using XRObserver;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub
{
    // Player-only scene copies. They never enter local parts/material lists or
    // create interactors, colliders, UI, avatars, terrain or flight playback.
    [DefaultExecutionOrder(950)]
    public sealed class JrcRemoteWorkstations:MonoBehaviour
    {
        HeightLanSession network;string roomId;RocketPartDefinition[] catalog;XRTabletopEffects effects;
        Func<int,JrcObserverWorkstation> resolveSeat;ObserverReplicaWorld world;
        readonly Dictionary<string,JrcWorkstationScene> applied=new();readonly HashSet<string> active=new();
        public ObserverReplicaWorld World=>world;public int PartCount=>world?world.Count:0;
        public void Setup(RocketPartDefinition[] parts,XRTabletopEffects visuals,Func<int,JrcObserverWorkstation> seats)
        {catalog=parts;effects=visuals;resolveSeat=seats;}
        public void Bind(HeightLanSession session){if(network==session&&roomId==session?.State?.roomId)return;Clear();network=session;roomId=session?.State?.roomId;}
        void Clear(){if(world)world.Clear();applied.Clear();}
        void LateUpdate()
        {
            if(!network||!network.Connected||network.State?.phase==HeightMatchPhase.Closed){if(applied.Count>0)Clear();return;}
            if(roomId!=network.State.roomId){Clear();roomId=network.State.roomId;}
            if(world&&world.ReferenceRoot&&!world.ReferenceRoot.gameObject.activeSelf)world.ReferenceRoot.gameObject.SetActive(true);
            active.Clear();
            foreach(var pair in network.WorkstationScenes)
            {
                var data=pair.Value;if(!data.Fresh||data.Workstation.roomId!=roomId||pair.Key==network.ClientId)continue;
                var member=network.State.members.FirstOrDefault(m=>m.id==pair.Key&&m.connected);if(member==null)continue;
                var seat=resolveSeat?.Invoke(member.seat);if(seat?.Valid()!=true||seat.roomId!=roomId)continue;
                if(!world)
                {
                    var root=new GameObject("Remote workstation visuals - read only").transform;
                    world=gameObject.AddComponent<ObserverReplicaWorld>();world.enabled=false;
                    world.Setup(new JrcObserverVisualFactory(catalog,effects,null),root,true);
                }
                if(!applied.TryGetValue(pair.Key,out var previous)||!ReferenceEquals(previous,data))
                {
                    // Normalize the sender's world to its capture workstation.
                    // The existing local seat supplies the presentation frame;
                    // no image pose or tracked camera is changed or required.
                    var origin=new JrcObserverWorkstation{roomId=roomId};
                    var frame=data.Workstation.Place(data.Frame,origin,Pose.identity);
                    if(!JrcObserverContent.Valid(frame,catalog,false))continue;
                    frame.physicalReference=false;frame.referenceId="virtual-world";
                    if(!world.Accept(frame))continue;applied[pair.Key]=data;
                }
                var target=world.SourceFrame(pair.Key);target.SetPositionAndRotation(seat.position,seat.rotation);target.localScale=seat.scale;
                active.Add(pair.Key);
            }
            if(!world)return;
            world.ReconcileSources(active);foreach(var id in applied.Keys.Where(id=>!active.Contains(id)).ToArray())applied.Remove(id);
            world.Tick(Time.unscaledTime);
        }
        void OnDisable(){Clear();if(world&&world.ReferenceRoot)world.ReferenceRoot.gameObject.SetActive(false);}
        void OnDestroy(){Clear();}
    }
}
