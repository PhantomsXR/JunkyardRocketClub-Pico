using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace JunkyardRocketClub.Multiplayer
{
    public sealed partial class HeightLanSession
    {
        readonly Dictionary<string,XRTabletopPose> tabletopPoses=new Dictionary<string,XRTabletopPose>();
        readonly Dictionary<string,double> poseAt=new Dictionary<string,double>();
        readonly Dictionary<string,int> poseSequences=new Dictionary<string,int>();
        readonly Dictionary<string,int> poseEpochs=new(),receivedPoseEpochs=new();
        readonly Dictionary<string,double> receivedPoseAt=new();
        bool sendingPose;
        // Legacy clients may still attach observer metadata. It is neither a
        // prerequisite nor authoritative placement data for ordinary player poses.
        static XRTabletopPose GameplayPose(XRTabletopPose pose)=>pose?.space!=null?pose.WithSpatialFrame(null):pose;
        public IReadOnlyDictionary<string,XRTabletopPose> TabletopPoses=>tabletopPoses;
        public bool TryGetTabletopPose(string id,out XRTabletopPose pose)
        {pose=null;return Connected&&receivedPoseAt.TryGetValue(id,out double at)&&clock.Elapsed.TotalSeconds-at<1&&tabletopPoses.TryGetValue(id,out pose);}
        void ResetPeerPose(Peer peer)
        {
            poseAt.Remove(peer.id);poseSequences.Remove(peer.id);
            peer.poseEpoch=poseEpochs.TryGetValue(peer.id,out int previous)?previous+1:1;poseEpochs[peer.id]=peer.poseEpoch;
        }
        void PruneTabletopPoses()
        {
            foreach(var id in tabletopPoses.Keys.Where(id=>State==null||State.phase==HeightMatchPhase.Closed||!State.members.Exists(m=>m.id==id&&m.connected)).ToArray())
            {tabletopPoses.Remove(id);receivedPoseAt.Remove(id);receivedPoseEpochs.Remove(id);}
            if(room!=null)foreach(var id in poseEpochs.Keys.Where(id=>!room.State.members.Exists(m=>m.id==id)).ToArray())
            {poseEpochs.Remove(id);poseSequences.Remove(id);poseAt.Remove(id);}
        }
        public async Task SendTabletopPose(XRTabletopPose pose)
        {
            pose=GameplayPose(pose);
            if(!Connected||sendingPose||pose==null||!pose.Valid())return;sendingPose=true;
            try{await SafeSend(new HeightLanMessage{type=pose.MessageType,pose=pose});}finally{sendingPose=false;}
        }
        async Task ReplyPose(Peer peer,HeightLanMessage message)
        {peer.poseSenders.Add(message.playerId);try{await Reply(peer,message);}finally{peer.poseSenders.Remove(message.playerId);}}
        void RelayTabletopPose(Peer peer,XRTabletopPose pose)
        {
            pose=GameplayPose(pose);
            if(pose==null||!pose.Valid()||room.State.phase==HeightMatchPhase.Closed||!room.State.members.Exists(p=>p.id==peer.id&&p.connected))return;double now=clock.Elapsed.TotalSeconds;
            if(poseAt.TryGetValue(peer.id,out double last)&&now-last<.075)return;
            if(poseSequences.TryGetValue(peer.id,out int sequence)&&pose.sequence<=sequence)return;
            poseAt[peer.id]=now;poseSequences[peer.id]=pose.sequence;
            // Sender identity comes from the authenticated TLS peer, never from the pose payload.
            // One pending pose per source/recipient: bounded to three in a four-person room,
            // without letting the first source starve the other players on a slow connection.
            foreach(var target in peers)if(target.id!=null&&target.id!=peer.id&&!target.sending&&!target.poseSenders.Contains(peer.id)&&!target.socket.Closed)
                _ = ReplyPose(target,new HeightLanMessage{type=pose.MessageType,playerId=peer.id,pose=pose,poseEpoch=peer.poseEpoch});
        }
        void ReceiveTabletopPose(HeightLanMessage m)
        {
            var pose=GameplayPose(m.pose);
            if(pose==null||!pose.Valid()||State==null||State.phase==HeightMatchPhase.Closed||m.playerId==ClientId||!State.members.Exists(p=>p.id==m.playerId&&p.connected)||m.poseEpoch<0)return;
            receivedPoseEpochs.TryGetValue(m.playerId,out int epoch);
            if(m.poseEpoch<epoch||m.poseEpoch==epoch&&tabletopPoses.TryGetValue(m.playerId,out var old)&&old.sequence>=pose.sequence)return;
            receivedPoseEpochs[m.playerId]=m.poseEpoch;tabletopPoses[m.playerId]=pose;receivedPoseAt[m.playerId]=clock.Elapsed.TotalSeconds;
        }
    }
}
