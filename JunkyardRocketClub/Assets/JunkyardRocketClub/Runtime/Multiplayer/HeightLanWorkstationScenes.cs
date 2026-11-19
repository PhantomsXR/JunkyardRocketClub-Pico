using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using XRObserver;
namespace JunkyardRocketClub.Multiplayer
{
    public sealed class JrcWorkstationScene
    {
        public readonly ObserverSnapshot Frame;public readonly JrcObserverWorkstation Workstation;public readonly int Epoch;public readonly float ReceivedAt;
        public bool Fresh=>Time.unscaledTime-ReceivedAt<1.5f;
        public JrcWorkstationScene(ObserverSnapshot frame,JrcObserverWorkstation workstation,int epoch)
        {Frame=frame;Workstation=workstation;Epoch=epoch;ReceivedAt=Time.unscaledTime;}
    }
    public sealed partial class HeightLanSession
    {
        readonly Dictionary<string,JrcWorkstationScene> workstationScenes=new();
        readonly Dictionary<string,int> workstationEpochs=new();bool sendingWorkstationScene;
        public IReadOnlyDictionary<string,JrcWorkstationScene> WorkstationScenes=>workstationScenes;
        bool ValidWorkstationScene(ObserverSnapshot frame,JrcObserverWorkstation workstation,string roomId)=>workstation?.roomId==roomId&&workstation.ValidScene(frame,catalog)&&frame.events.Length==0&&frame.entities.All(e=>e.image==null||e.image.Empty);
        public async Task SendWorkstationScene(ObserverSnapshot frame,JrcObserverWorkstation workstation)
        {
            if(!Connected||suspended||sendingWorkstationScene||frame?.sourceId!=ClientId||!ValidWorkstationScene(frame,workstation,State?.roomId))return;
            sendingWorkstationScene=true;
            try{await SafeSend(new HeightLanMessage{type="xr-workstation-scene-v1",spectatorSource=frame,spectatorWorkstation=workstation});}
            finally{sendingWorkstationScene=false;}
        }
        async Task ReplyWorkstationScene(Peer peer,HeightLanMessage message)
        {peer.workstationSenders.Add(message.playerId);try{await Reply(peer,message);}finally{peer.workstationSenders.Remove(message.playerId);}}
        void RelayWorkstationScene(Peer peer,HeightLanMessage message)
        {
            var frame=message.spectatorSource;var workstation=message.spectatorWorkstation;
            if(room.State.phase==HeightMatchPhase.Closed)return;
            if(!room.State.members.Any(m=>m.id==peer.id&&m.connected)||frame?.sourceId!=peer.id||!ValidWorkstationScene(frame,workstation,room.State.roomId))throw new InvalidDataException("Invalid player workstation scene");
            double now=clock.Elapsed.TotalSeconds;
            if(now-peer.workstationAt<.08||peer.workstationStream==frame.streamId&&frame.sequence<=peer.workstationSequence)return;
            peer.workstationAt=now;peer.workstationStream=frame.streamId;peer.workstationSequence=frame.sequence;
            // One pending scene per source/recipient. These are player visuals,
            // independent of spectator capacity, image tracking and room seats.
            foreach(var target in peers)if(target.id!=null&&target.id!=peer.id&&!target.sending&&!target.workstationSenders.Contains(peer.id)&&!target.socket.Closed)
                _ = ReplyWorkstationScene(target,new HeightLanMessage{type="xr-workstation-scene-v1",playerId=peer.id,poseEpoch=peer.poseEpoch,spectatorSource=frame,spectatorWorkstation=workstation});
        }
        void ReceiveWorkstationScene(HeightLanMessage message)
        {
            var frame=message.spectatorSource;string id=message.playerId;
            if(State==null||State.phase==HeightMatchPhase.Closed||id==ClientId||frame?.sourceId!=id||!State.members.Any(m=>m.id==id&&m.connected)||message.poseEpoch<0||!ValidWorkstationScene(frame,message.spectatorWorkstation,State.roomId))return;
            workstationEpochs.TryGetValue(id,out int epoch);workstationScenes.TryGetValue(id,out var previous);
            if(message.poseEpoch<epoch||message.poseEpoch==epoch&&previous!=null&&previous.Frame.streamId==frame.streamId&&frame.sequence<=previous.Frame.sequence)return;
            workstationEpochs[id]=message.poseEpoch;workstationScenes[id]=new JrcWorkstationScene(frame,message.spectatorWorkstation,message.poseEpoch);
        }
        void PruneWorkstationScenes()
        {
            foreach(var id in workstationScenes.Keys.Where(id=>State==null||State.phase==HeightMatchPhase.Closed||!State.members.Any(m=>m.id==id&&m.connected)).ToArray())workstationScenes.Remove(id);
            foreach(var id in workstationEpochs.Keys.Where(id=>State==null||State.phase==HeightMatchPhase.Closed||!State.members.Any(m=>m.id==id)).ToArray())workstationEpochs.Remove(id);
        }
        void ClearWorkstationScenes(){workstationScenes.Clear();workstationEpochs.Clear();}
    }
}
