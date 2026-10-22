using UnityEngine;
namespace JunkyardRocketClub
{
    // Non-colliding references mark the same world heights used by task settlement.
    public sealed class WorkshopFlightPresentation:MonoBehaviour
    {
        public WorkshopSession session;
        public string StateLabel {get;private set;}="";
        public bool TargetsVisible=>lower&&lower.gameObject.activeSelf;
        public float LowerHeight=>lower?lower.position.y-session.launchPosition.y:0;
        public float UpperHeight=>upper?upper.position.y-session.launchPosition.y:0;
        Transform lower,upper;FlightReport report;int seen;float cueUntil;
        public void Setup(WorkshopSession owner)
        {
            session=owner;if(!owner.feedback.Flight)owner.gameObject.AddComponent<WorkshopFlightFeedback>().Setup(owner);
            lower=Ring("目标高度",WorkshopArt.Teal);upper=Ring("高度上限",WorkshopArt.Orange);
            lower.gameObject.SetActive(false);upper.gameObject.SetActive(false);
        }
        Transform Ring(string name,Color color)
        {
            var points=new Vector3[65];for(int i=0;i<points.Length;i++){float a=i*Mathf.PI/32;points[i]=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));}
            color.a=.58f;var line=WorkshopArt.Line(name,transform,points,color,.012f);
            Destroy(line.sharedMaterial);line.sharedMaterial=new Material(WorkshopAssets.Get<Material>("Materials/WaterMist"));line.startColor=line.endColor=color;
            line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;return line.transform;
        }
        public void Refresh()
        {
            if(!session||!lower)return;
            bool show=session.phase==SessionPhase.Countdown||session.phase==SessionPhase.Flying||
                session.Mission.kind==MissionKind.TargetRing&&(session.phase==SessionPhase.Build||session.phase==SessionPhase.Mounted||session.phase==SessionPhase.Pumping);
            lower.gameObject.SetActive(show);upper.gameObject.SetActive(show&&session.Mission.kind==MissionKind.HeightWindow);
            bool gate=session.Mission.kind==MissionKind.TargetRing;
            lower.localScale=Vector3.one*(gate?WorkshopMission.RingRadius:1.9f);upper.localScale=Vector3.one*1.9f;
            lower.position=session.launchPosition+(gate?WorkshopMission.RingCenter:Vector3.up*session.Mission.minimumHeight);
            upper.position=session.launchPosition+Vector3.up*session.Mission.maximumHeight;
            if(session.CurrentReport!=report){report=session.CurrentReport;seen=0;StateLabel="";cueUntil=0;}
            if(session.IsPaused)return;
            if((session.phase==SessionPhase.Flying||session.phase==SessionPhase.Result)&&report!=null)
            {
                while(seen<report.events.Count)
                {
                    var item=report.events[seen++];string label=null,key="tap";float pitch=1;
                    if(item.kind=="RING_PASSED"){label="穿环成功 · 等待落地判定";key="record";}
                    if(item.kind=="RING_MISSED"){label="偏离环心 "+item.distance.ToString("F2")+" m";key="fail";}
                    if(item.kind=="PROPULSION_ENDED"){label="推进结束 · 惯性上升";key=null;}
                    if(item.kind=="TARGET_HEIGHT"){label="已跨过目标高度 · 等待落地判定";pitch=1.3f;}
                    if(item.kind=="OVER_HEIGHT"){label="已超出高度上限";pitch=.8f;}
                    if(item.kind=="APOGEE"){label="到达最高点 · 开始回落";key=null;}
                    if(item.kind=="LANDED"){label="已落地 · 查看试射记录";key=null;}
                    if(label!=null){StateLabel=label;cueUntil=Time.time+1.1f;if(key!=null)session.feedback.Play(key,session.buildPosition,null,pitch);}
                }
                if(Time.time>=cueUntil)StateLabel=session.phase==SessionPhase.Result?"试射已结束":session.LiveVelocity.y>0?"火箭正在上升":"火箭正在回落";
            }
            else StateLabel=session.phase==SessionPhase.Countdown?"目标高度环已就位":"";
        }
        void Update(){Refresh();}
        void OnDestroy()
        {foreach(var ring in new[]{lower,upper})if(ring)Destroy(ring.GetComponent<LineRenderer>().sharedMaterial);}
    }
}
