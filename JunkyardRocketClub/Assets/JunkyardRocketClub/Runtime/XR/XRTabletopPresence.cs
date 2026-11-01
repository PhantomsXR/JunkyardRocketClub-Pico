using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.XR;

namespace JunkyardRocketClub
{
    [Serializable]
    public sealed class XRTabletopPose
    {
        public int sequence;
        public bool headTracked,leftTracked,rightTracked;
        public Vector3 head,left,right;
        public Quaternion headRotation=Quaternion.identity,leftRotation=Quaternion.identity,rightRotation=Quaternion.identity;
        public bool Valid()
        {
            bool Position(Vector3 p)=>float.IsFinite(p.sqrMagnitude)&&p.sqrMagnitude<25;
            bool Rotation(Quaternion q){float n=q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w;return float.IsFinite(n)&&n>.95f&&n<1.05f;}
            return sequence>=0&&Position(head)&&Position(left)&&Position(right)&&Rotation(headRotation)&&Rotation(leftRotation)&&Rotation(rightRotation);
        }
    }

    public sealed class XRTabletopPresence:MonoBehaviour
    {
        XRTabletopWorkshop table;readonly Dictionary<string,XRTabletopAvatar> avatars=new Dictionary<string,XRTabletopAvatar>();
        float sendAt;bool sending;int sequence;
        public int AvatarCount=>avatars.Count;
        public void Setup(XRTabletopWorkshop owner){table=owner;}
        public XRTabletopPose Capture()
        {
            var rig=table.Session.rig;var pose=new XRTabletopPose{sequence=++sequence};
            bool Tracked(XRNode node){var d=InputDevices.GetDeviceAtXRNode(node);return d.TryGetFeatureValue(CommonUsages.isTracked,out bool yes)&&yes;}
            void Read(Transform source,out Vector3 position,out Quaternion rotation){position=source?rig.transform.InverseTransformPoint(source.position):Vector3.zero;rotation=source?Quaternion.Inverse(rig.transform.rotation)*source.rotation:Quaternion.identity;}
            pose.headTracked=!rig.desktop&&Tracked(XRNode.Head);pose.leftTracked=!rig.desktop&&Tracked(XRNode.LeftHand);pose.rightTracked=!rig.desktop&&Tracked(XRNode.RightHand);
            Read(rig.view.transform,out pose.head,out pose.headRotation);Read(rig.NativeLeft,out pose.left,out pose.leftRotation);Read(rig.NativeRight,out pose.right,out pose.rightRotation);return pose;
        }
        async void Send(JunkyardRocketClub.Multiplayer.HeightLanSession net)
        {sending=true;try{await net.SendTabletopPose(Capture());}finally{sending=false;}}
        void Update()
        {
            if(!table||!table.Session)return;var net=table.Session.heightWorkshop.Friends.Network;
            if(net?.State==null){Clear();return;}
            foreach(var id in avatars.Keys.Where(id=>!net.State.members.Any(p=>p.id==id)).ToArray()){Destroy(avatars[id].gameObject);avatars.Remove(id);}
            var own=net.State.members.FirstOrDefault(p=>p.id==net.ClientId);
            foreach(var member in net.State.members.Where(p=>p.id!=net.ClientId))
            {
                if(!avatars.TryGetValue(member.id,out var avatar))
                {
                    if(!table.AvatarPrefab)continue;avatar=Instantiate(table.AvatarPrefab,transform).GetComponent<XRTabletopAvatar>();avatars.Add(member.id,avatar);
                    avatar.Identity(member.name,new Color(.30f+.12f*(member.seat%3),.60f,.85f));
                    if(avatar.nameTag&&table.RuntimeFont)avatar.nameTag.font=table.RuntimeFont;
                }
                int relative=(member.seat-(own?.seat??0)+4)%4;var turn=Quaternion.Euler(0,-90*relative,0);
                avatar.transform.SetPositionAndRotation(new Vector3(table.Board.position.x,0,table.Board.position.z)+turn*(Vector3.back*.98f),turn);
                if(net.TabletopPoses.TryGetValue(member.id,out var pose))avatar.Apply(pose);
                if(avatar.nameTag)avatar.nameTag.transform.rotation=table.Session.rig.view.transform.rotation;
            }
            if(net.Connected&&!sending&&Time.unscaledTime>=sendAt){sendAt=Time.unscaledTime+.10f;Send(net);}
        }
        void Clear(){foreach(var avatar in avatars.Values)if(avatar)Destroy(avatar.gameObject);avatars.Clear();}
        void OnDestroy(){Clear();}
    }
}
