using System.Collections.Generic;
using System.Threading.Tasks;

namespace JunkyardRocketClub.Multiplayer
{
    public sealed partial class HeightLanSession
    {
        readonly Dictionary<string,XRTabletopPose> tabletopPoses=new Dictionary<string,XRTabletopPose>();
        readonly Dictionary<string,double> poseAt=new Dictionary<string,double>();
        readonly Dictionary<string,int> poseSequences=new Dictionary<string,int>();
        public IReadOnlyDictionary<string,XRTabletopPose> TabletopPoses=>tabletopPoses;
        public async Task SendTabletopPose(XRTabletopPose pose)
        {if(Connected&&pose!=null&&pose.Valid())await SafeSend(new HeightLanMessage{type="xr-tabletop-pose-v1",pose=pose});}
        void RelayTabletopPose(Peer peer,XRTabletopPose pose)
        {
            if(pose==null||!pose.Valid())return;double now=clock.Elapsed.TotalSeconds;
            if(poseAt.TryGetValue(peer.id,out double last)&&now-last<.075)return;
            if(poseSequences.TryGetValue(peer.id,out int sequence)&&pose.sequence<=sequence)return;
            poseAt[peer.id]=now;poseSequences[peer.id]=pose.sequence;
            // Sender identity comes from the authenticated TLS peer, never from the pose payload.
            foreach(var target in peers)if(target.id!=null&&target.id!=peer.id&&!target.sending&&!target.socket.Closed)
                _ = Reply(target,new HeightLanMessage{type="xr-tabletop-pose-v1",playerId=peer.id,pose=pose});
        }
        void ReceiveTabletopPose(HeightLanMessage m)
        {
            if(m.pose==null||!m.pose.Valid()||State==null||!State.members.Exists(p=>p.id==m.playerId))return;
            if(tabletopPoses.TryGetValue(m.playerId,out var old)&&old.sequence>=m.pose.sequence)return;
            tabletopPoses[m.playerId]=m.pose;
        }
    }
}
