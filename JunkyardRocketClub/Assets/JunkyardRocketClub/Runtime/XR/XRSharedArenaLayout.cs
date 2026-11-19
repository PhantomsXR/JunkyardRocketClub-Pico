using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    // Roster-aware content coordinates; the tracked rig and personal UI never move during roster changes.
    [ExecuteAlways]
    public sealed class XRSharedArenaLayout:MonoBehaviour
    {
        public const float ArtworkWidth=1.18f,ArtworkDepth=.95f;
        [InspectorName("四人场地宽度（米）"),Min(.8f)]public float fieldWidthMetres=1.8f;
        [InspectorName("近侧留白（米）"),Min(.15f)]public float assemblyEdgeGap=.23f;
        [InspectorName("编辑器预览人数"),Range(1,4)]public int previewPlayers=1;
        public Transform[] launchPads=new Transform[4],workstations=new Transform[4],padVisuals=new Transform[4];
        public Transform landscapeCenter;public float workRadius=.30f;
        public static readonly Color[] SeatColors={new Color(.96f,.43f,.23f),new Color(.20f,.61f,.67f),new Color(.89f,.72f,.33f),new Color(.38f,.68f,.49f)};
        [System.NonSerialized]Transform[] boards;
        int[] seats={1};int rosterHash=int.MinValue;XRTabletopWorkshop table;
        float appliedWidth=-1,appliedGap=-1;int appliedCount;
        bool sharedCard;Pose sharedPose;Vector3 sharedScale;
        public bool SharedCardAligned=>sharedCard;
        public void SetSharedCardFrame(Pose pose,Vector3 scale,bool active)
        {
            if(sharedCard==active&&(!active||Vector3.Distance(sharedPose.position,pose.position)<.001f&&Quaternion.Angle(sharedPose.rotation,pose.rotation)<.1f&&(sharedScale-scale).sqrMagnitude<.000001f))return;
            sharedCard=active;sharedPose=pose;sharedScale=scale;ApplyDimensions();
        }
        public int PlayerCount=>seats.Length;
        public float EffectiveWidthMetres=>Mathf.Max(.8f,fieldWidthMetres)*(PlayerCount==1?.84f:PlayerCount==2?.92f:PlayerCount==3?.97f:1);
        public float LandscapeScale=>EffectiveWidthMetres/ArtworkWidth;
        public float FieldDepthMetres=>ArtworkDepth*LandscapeScale;
        public float WorkCentreRadius=>FieldDepthMetres*.5f+Mathf.Max(.15f,assemblyEdgeGap);
        public float ViewerRadius=>WorkCentreRadius+.45f;
        public float LaunchHaloRadius=>.074f*LandscapeScale;
        public int DimensionRevision {get;private set;}
        public void Bind(XRTabletopWorkshop value){table=value;rosterHash=int.MinValue;SyncParticipants();}
        public int SeatId(int slot)=>seats[Mathf.Clamp(slot,0,seats.Length-1)];
        public int SlotForSeat(int seat)=>System.Array.IndexOf(seats,seat);
        public bool SlotActive(int slot)=>slot>=0&&slot<PlayerCount;
        public Quaternion SeatRotation(int slot)
        {if(sharedCard&&slot<seats.Length)slot=System.Array.IndexOf(seats.OrderBy(s=>s).ToArray(),seats[slot]);
            float angle=PlayerCount==2?slot*180:PlayerCount==3&&slot==2?270:slot*90;return Quaternion.Euler(0,-angle,0);}
        public void SetParticipants(int[] actualSeats,int localSeat=1)
        {
            var next=(actualSeats??new[]{localSeat}).Where(s=>s>=1&&s<=4).Distinct().OrderBy(s=>(s-localSeat+4)%4).ToArray();
            if(next.Length==0)next=new[]{localSeat};if(seats.SequenceEqual(next)&&appliedCount==next.Length)return;
            seats=next;ApplyDimensions();
        }
        void SyncParticipants()
        {
            if(!table||!table.Session)return;
            if(table.Session.phase==SessionPhase.Countdown||table.Session.phase==SessionPhase.Flying||table.Session.IsTransferring)return;
            var net=table.Session.heightWorkshop.Friends.Network;var members=net?.State?.members;
            int own=members?.FirstOrDefault(m=>m.id==net.ClientId)?.seat??1,hash=own;
            if(members!=null)foreach(var member in members.OrderBy(m=>m.seat))hash=hash*31+member.seat;
            if(hash==rosterHash)return;rosterHash=hash;SetParticipants(members?.Select(m=>m.seat).ToArray()??new[]{1},own);
        }
        void Awake(){ApplyDimensions();}
        void LateUpdate()
        {
            if(Application.isPlaying)SyncParticipants();else if(PlayerCount!=Mathf.Clamp(previewPlayers,1,4))SetParticipants(Enumerable.Range(1,Mathf.Clamp(previewPlayers,1,4)).ToArray());
            if(!Mathf.Approximately(appliedWidth,fieldWidthMetres)||!Mathf.Approximately(appliedGap,assemblyEdgeGap)||appliedCount!=PlayerCount)ApplyDimensions();
        }
        [ContextMenu("应用场地尺寸与人数")]
        public void ApplyDimensions()
        {
            var layout=GetComponent<XRAssemblySceneLayout>();if(!layout||!layout.playSpaceAnchor||!layout.assemblyAnchor||!landscapeCenter)return;
            var frame=layout.playSpaceAnchor;var assembly=frame.InverseTransformPoint(layout.assemblyAnchor.position);
            var centre=new Vector3(assembly.x,0,assembly.z+WorkCentreRadius);
            if(table&&table.SceneTransition&&table.SceneTransition.SceneRoot==landscapeCenter)table.SceneTransition.SetRestScale(Vector3.one*LandscapeScale);else landscapeCenter.localScale=Vector3.one*LandscapeScale;
            landscapeCenter.SetPositionAndRotation(sharedCard?sharedPose.position:frame.TransformPoint(centre),sharedCard?sharedPose.rotation:frame.rotation);
            if(sharedCard){var parentScale=landscapeCenter.parent?landscapeCenter.parent.lossyScale:Vector3.one;landscapeCenter.localScale=new Vector3(sharedScale.x/parentScale.x,sharedScale.y/parentScale.y,sharedScale.z/parentScale.z);}
            for(int i=0;i<4;i++)
            {
                var turn=SeatRotation(i);var direction=turn*Vector3.back;var pad=new Vector3(direction.x*.435f,.081f,direction.z*.355f);
                bool active=SlotActive(i);
                if(i<launchPads.Length&&launchPads[i]){launchPads[i].localPosition=pad;launchPads[i].gameObject.SetActive(active);}
                if(i<padVisuals.Length&&padVisuals[i])
                {
                    var visual=padVisuals[i];visual.gameObject.SetActive(active);visual.localPosition=new Vector3(pad.x,0,pad.z);visual.localRotation=turn;
                    if(active)
                    {
                        var text=visual.GetComponentInChildren<TMPro.TMP_Text>(true);if(text)text.text=SeatId(i).ToString();
                        foreach(var renderer in visual.GetComponentsInChildren<MeshRenderer>())if(renderer.name.Contains("Coral"))
                        {var properties=new MaterialPropertyBlock();renderer.GetPropertyBlock(properties);properties.SetColor("_BaseColor",SeatColors[SeatId(i)-1]);renderer.SetPropertyBlock(properties);}
                    }
                }
                if(i>0&&i<workstations.Length&&workstations[i])
                {
                    var point=centre+new Vector3(direction.x*(EffectiveWidthMetres*.5f+assemblyEdgeGap),assembly.y,direction.z*WorkCentreRadius);
                    workstations[i].SetPositionAndRotation(frame.TransformPoint(point),frame.rotation*turn);workstations[i].gameObject.SetActive(active);
                }
            }
            SyncBoards();appliedWidth=fieldWidthMetres;appliedGap=assemblyEdgeGap;appliedCount=PlayerCount;DimensionRevision++;
        }
        void SyncBoards()
        {if(boards==null)return;var layout=GetComponent<XRAssemblySceneLayout>();for(int i=0;i<boards.Length;i++)if(boards[i]&&i<launchPads.Length&&launchPads[i])boards[i].SetPositionAndRotation(launchPads[i].position,sharedCard?landscapeCenter.rotation:layout.playSpaceAnchor.rotation);}
        public Transform BoardFor(int slot)
        {
            slot=Mathf.Clamp(slot,0,3);if(boards==null||boards.Length!=4)boards=new Transform[4];if(boards[slot])return boards[slot];
            var frame=GetComponent<XRAssemblySceneLayout>().playSpaceAnchor;var board=new GameObject("Seat "+(slot+1)+" · flight coordinates").transform;board.SetParent(frame,false);board.SetPositionAndRotation(launchPads[slot].position,sharedCard?landscapeCenter.rotation:frame.rotation);boards[slot]=board;return board;
        }
        public Vector3 ViewerPosition(int slot)
        {var frame=GetComponent<XRAssemblySceneLayout>().playSpaceAnchor;var point=workstations[slot].position+frame.rotation*SeatRotation(slot)*Vector3.back*.45f;return new Vector3(point.x,0,point.z);}
        public Vector3 Center=>landscapeCenter?landscapeCenter.position:transform.position;
        void OnDrawGizmosSelected(){for(int i=0;i<PlayerCount;i++)if(i<workstations.Length&&workstations[i]){Gizmos.color=SeatColors[SeatId(i)-1];Gizmos.DrawWireSphere(workstations[i].position,workRadius);}}
    }
}
