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
        // 0: legacy floor coordinates; 1: the sender's assembly workstation, in metres.
        public int reference;
        public XRSharedPoseFrame space;
        public string avatarId;
        public XRAvatarRecipe appearance;
        public bool customAvatar;
        // Observer metadata belongs to its own payload; never mutate the gameplay stream.
        internal XRTabletopPose WithSpatialFrame(XRSharedPoseFrame frame)
        {var copy=(XRTabletopPose)MemberwiseClone();copy.space=frame;return copy;}
        public string MessageType=>reference==1?"xr-tabletop-pose-v2":"xr-tabletop-pose-v1";
        public bool headTracked,leftTracked,rightTracked,leftController,rightController;
        public Vector3 head,left,right;
        public Quaternion headRotation=Quaternion.identity,leftRotation=Quaternion.identity,rightRotation=Quaternion.identity;
        public string leftJoints,rightJoints;public int leftJointMask,rightJointMask;
        public bool Valid()
        {
            bool Position(Vector3 p)=>float.IsFinite(p.sqrMagnitude)&&p.sqrMagnitude<25;
            bool Rotation(Quaternion q){float n=q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w;return float.IsFinite(n)&&n>.95f&&n<1.05f;}
            bool Hand(bool tracked,bool controller,string packed,int mask)=>
                (!controller||tracked)&&(!controller||mask==0)&&
                (tracked||mask==0)&&XRAvatarHandCodec.Decode(packed,mask);
            return sequence>=0&&XRAvatarCatalog.ValidId(avatarId)&&(!customAvatar||appearance!=null&&appearance.Valid())&&(reference==0||reference==1)&&(space==null||reference==1&&space.Valid())&&Position(head)&&Position(left)&&Position(right)&&Rotation(headRotation)&&Rotation(leftRotation)&&Rotation(rightRotation)&&
                Hand(leftTracked,leftController,leftJoints,leftJointMask)&&Hand(rightTracked,rightController,rightJoints,rightJointMask);
        }
    }

    public sealed class XRTabletopPresence:MonoBehaviour
    {
        sealed class PendingAvatar {public AsyncInstantiateOperation<GameObject> operation;public string appearance;public int previousArrival;}
        XRTabletopWorkshop table;readonly Dictionary<string,XRTabletopAvatar> avatars=new();
        readonly Dictionary<string,PendingAvatar> pending=new();Transform staging;
        JunkyardRocketClub.Multiplayer.HeightLanSession session;Transform reference;
        float sendAt;bool sending;int sequence;
        public IXRAvatarPoseSource PoseSource {get;set;}
        public XRRoomVoice Voice {get;private set;}
        public int AvatarCount=>avatars.Count;
        public IReadOnlyDictionary<string,XRTabletopAvatar> Avatars=>avatars;
        public Transform CaptureReference=>reference;
        public void Setup(XRTabletopWorkshop owner)
        {
            table=owner;Voice=gameObject.AddComponent<XRRoomVoice>();Voice.Setup(table);PoseSource=new XRNativeAvatarPoseSource(table.Session.rig);
            gameObject.AddComponent<XRRoomAudioMix>().Setup(table,Voice);
            reference=new GameObject("Avatar capture · workstation coordinates").transform;reference.SetParent(transform,false);
            staging=new GameObject("Avatar preparation").transform;staging.SetParent(transform,false);staging.gameObject.SetActive(false);
        }
        public XRTabletopPose Capture()
        {
            reference.SetPositionAndRotation(table.Layout.assemblyAnchor.position,table.Layout.playSpaceAnchor.rotation);
            // Keep the existing workstation frame, regardless of card availability.
            // The observer adapter records this frame's actual world scale separately.
            reference.localScale=Vector3.one;
            var pose=PoseSource.Read(reference,++sequence);if(pose!=null)
            {
                pose.appearance=XRAvatarSelection.Recipe;pose.customAvatar=pose.appearance!=null;pose.avatarId=pose.customAvatar?"crew":XRAvatarSelection.Id;pose.space=null;
            }
            return pose;
        }
        async void Send(JunkyardRocketClub.Multiplayer.HeightLanSession net)
        {sending=true;try{await net.SendTabletopPose(Capture());}finally{sending=false;}}
        void Update()
        {
            if(!table||!table.Session)return;var net=table.Session.heightWorkshop.Friends.Network;
            if(net!=session){Clear();session=net;sequence=0;sendAt=0;}
            // Async catalog preparation completes under the existing loading state.
            // Pose capture also reads avatar parts, so defer it with the visuals.
            if(table.Session.heightWorkshop.Friends.Connecting)return;
            if(net?.State==null||net.State.phase==JunkyardRocketClub.Multiplayer.HeightMatchPhase.Closed){Clear();return;}
            foreach(var id in avatars.Keys.Where(id=>!net.State.members.Any(p=>p.id==id)).ToArray()){Destroy(avatars[id].gameObject);avatars.Remove(id);}
            foreach(var id in pending.Keys.Where(id=>!net.State.members.Any(p=>p.id==id)).ToArray()){Release(pending[id]);pending.Remove(id);}
            var arena=table.Layout.GetComponent<XRSharedArenaLayout>();bool placed=table.Layout.gameObject.activeInHierarchy;
            bool created=false;
            foreach(var member in net.State.members.Where(p=>p.id!=net.ClientId))
            {
                bool hasPose=net.TryGetTabletopPose(member.id,out var pose);
                var appearance=XRAvatarCatalog.Active?.Resolve(hasPose&&pose.customAvatar?"crew":hasPose?pose.avatarId:null);
                var prefab=appearance?.prefab??table.AvatarPrefab;string appearanceId=appearance?.id??"";
                int previousArrival=-1;
                if(avatars.TryGetValue(member.id,out var previous)&&hasPose&&previous.appearanceId!=appearanceId)
                {if(created)continue;if(previous.Fresh)previousArrival=previous.ArrivalCount;previous.gameObject.SetActive(false);Destroy(previous.gameObject);avatars.Remove(member.id);}
                if(!avatars.TryGetValue(member.id,out var avatar))
                {
                    if(pending.TryGetValue(member.id,out var request)&&request.appearance!=appearanceId)
                    {if(created)continue;previousArrival=Mathf.Max(previousArrival,request.previousArrival);Release(request);pending.Remove(member.id);request=null;}
                    if(request==null)
                    {
                        if(!prefab||created)continue;created=true;
                        pending[member.id]=new PendingAvatar{operation=InstantiateAsync(prefab,staging),appearance=appearanceId,previousArrival=previousArrival};continue;
                    }
                    if(!request.operation.isDone||created)continue;created=true;pending.Remove(member.id);
                    // Inactive staging prevents an unconfigured body or name label
                    // flashing before pose/identity is applied on Unity's main thread.
                    var instance=request.operation.Result[0];instance.SetActive(false);instance.transform.SetParent(transform,false);
                    avatar=instance.GetComponent<XRTabletopAvatar>();avatar.appearanceId=appearanceId;if(request.previousArrival>=0)avatar.PreserveArrival(request.previousArrival);avatars.Add(member.id,avatar);
                    if(avatar.nameTag&&table.RuntimeFont)avatar.nameTag.font=table.RuntimeFont;
                    avatar.ClearPose();instance.SetActive(true);
                }
                avatar.Identity(member.name,XRSharedArenaLayout.SeatColors[Mathf.Clamp(member.seat-1,0,3)]);avatar.SetUserLabel(member.id,table.Session.rig.view.transform);avatar.SetSpeaking(Voice&&Voice.IsSpeaking(member.id));
                int slot=arena?arena.SlotForSeat(member.seat):-1;
                bool online=placed&&net.Connected&&member.connected&&(!arena||slot>=0);avatar.SetConnected(online);if(!online)continue;

                if(!hasPose){avatar.ClearPose();continue;}
                var turn=table.Layout.playSpaceAnchor.rotation*(arena?arena.SeatRotation(slot):Quaternion.Euler(0,-90*(member.seat-1),0));
                var origin=pose.reference==1?(arena?arena.workstations[slot].position:table.Layout.assemblyAnchor.position):
                    arena?arena.ViewerPosition(slot):new Vector3(table.Board.position.x,0,table.Board.position.z)+turn*(Vector3.back*.98f);
                avatar.transform.SetPositionAndRotation(origin,turn);
                int arrived=avatar.ArrivalCount;avatar.Apply(pose);if(avatar.ArrivalCount!=arrived&&table.Effects)table.Effects.Emit("TELEPORT",avatar.transform.TransformPoint(pose.head+Vector3.down*.45f));
            }
            if(placed&&net.Connected&&!sending&&Time.unscaledTime>=sendAt){sendAt=Time.unscaledTime+.10f;Send(net);}
        }
        void Release(PendingAvatar request)
        {
            if(!request.operation.isDone){request.operation.Cancel();return;}
            foreach(var instance in request.operation.Result??Array.Empty<GameObject>())if(instance){instance.SetActive(false);Destroy(instance);}
        }
        void Clear(){foreach(var request in pending.Values)Release(request);pending.Clear();foreach(var avatar in avatars.Values)if(avatar)Destroy(avatar.gameObject);avatars.Clear();}
        void OnDestroy(){Clear();if(reference)Destroy(reference.gameObject);}
    }
}
