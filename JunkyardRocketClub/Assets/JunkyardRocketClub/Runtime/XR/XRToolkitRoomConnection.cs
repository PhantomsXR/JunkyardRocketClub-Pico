using System;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        Surface roomConnectionSurface;XRRoomConnectionSpinner roomConnectionSpinner;
        bool roomConnectionWasPending;float roomConnectionHoldUntil=-1;
        bool RoomConnectionPending=>Club.Friends&&(Club.Friends.Connecting||RoomMode&&Club.Friends.Network.State==null);
        public bool RoomConnectionShowing=>RoomConnectionPending||RoomMode&&Time.unscaledTime<roomConnectionHoldUntil;
        public Surface RoomConnectionSurface=>roomConnectionSurface;
        void RefreshRoomConnection()
        {
            bool pending=RoomConnectionPending;
            // Keep a brief transition on fast local hosts, with no invented progress.
            if(pending&&!roomConnectionWasPending)roomConnectionHoldUntil=Time.unscaledTime+.35f;
            if(!pending&&!RoomMode)roomConnectionHoldUntil=-1;
            roomConnectionWasPending=pending;
            if(RoomConnectionShowing&&roomConnectionSurface==null)
            {
                roomConnectionSurface=TableSurface("room-connection-status",new Vector2(320,146),new Vector3(0,0,-.035f));
                roomConnectionSurface.Passive=true;SetInputReady(roomConnectionSurface,false);Show(roomConnectionSurface,false);
                roomConnectionSpinner=new XRRoomConnectionSpinner{Ink=()=>Colour(XRUIColorRole.Icon),ReducedMotion=()=>S.progress.data.uiReduceMotion};
                Absolute(roomConnectionSpinner,new Vector2(128,12),new Vector2(64,64));roomConnectionSurface.Root.Add(roomConnectionSpinner);
                var title=Text(roomConnectionSurface.Root,"room-connection-title","",21);Absolute(title,new Vector2(10,88),new Vector2(300,38));title.style.unityTextAlign=TextAnchor.MiddleCenter;
            }
            if(roomConnectionSurface==null)return;
            Set("room-connection-title",Club.Friends.CreatingRoom?"正在创建房间":"正在加入房间");
            Place(roomConnectionSurface);Show(roomConnectionSurface,RoomConnectionShowing);
        }
    }
    sealed class XRRoomConnectionSpinner:VisualElement
    {
        public Func<Color> Ink;public Func<bool> ReducedMotion;
        public XRRoomConnectionSpinner(){pickingMode=PickingMode.Ignore;generateVisualContent+=Draw;}
        void Draw(MeshGenerationContext context)
        {
            var paint=context.painter2D;paint.lineWidth=3;paint.lineCap=LineCap.Round;
            var center=contentRect.center;float radius=Mathf.Min(contentRect.width,contentRect.height)*.39f;var ink=Ink?.Invoke()??Color.white;
            void Arc(float start,float sweep,int steps)
            {
                paint.BeginPath();for(int i=0;i<=steps;i++){float a=(start+sweep*i/steps)*Mathf.Deg2Rad;var p=center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius;if(i==0)paint.MoveTo(p);else paint.LineTo(p);}paint.Stroke();
            }
            var track=ink;track.a*=.2f;paint.strokeColor=track;Arc(0,360,48);paint.strokeColor=ink;Arc(ReducedMotion?.Invoke()==true?-90:Time.unscaledTime*180,105,24);
        }
    }
}
