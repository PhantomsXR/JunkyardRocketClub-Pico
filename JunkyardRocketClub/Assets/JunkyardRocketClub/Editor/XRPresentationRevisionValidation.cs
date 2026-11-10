#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static readonly string PresentationOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRPresentationRevision"));
        static async Task VerifyCenteredUnlock(WorkshopSession s,Action<bool,string> check,Func<string,bool,Task> tap)
        {
            Directory.CreateDirectory(PresentationOutput);var ui=s.Tabletop.Workspace.UI;var part=s.shop.catalog.First(p=>!s.progress.Owns(p)&&s.progress.HasPartAccess(p)&&s.progress.UnlockPrice(p)<=s.progress.data.coins);
            int coins=s.progress.data.coins,price=s.progress.UnlockPrice(part);ui.Controller.Inspect(part);await Frames(60);await tap("material-select",false);await Frames(5);
            var rect=(RectTransform)ui.Popover.transform;var center=rect.TransformPoint(new Vector3(0,rect.rect.height*.5f,0));var local=s.rig.view.transform.InverseTransformPoint(center);
            check(Mathf.Abs(local.x)<.002f&&Mathf.Abs(local.y)<.002f&&Mathf.Abs(local.z-.42f)<.002f&&s.progress.data.coins==coins,"Real item-unlock confirmation is centered in the view and spends no coins before confirmation");
            CaptureUsabilityDetail(s,"01-centered-unlock",center,-rect.forward*.42f,PresentationOutput,55);
            await tap("confirm",false);check(s.progress.Owns(part)&&s.progress.data.coins==coins-price,"Centered native confirmation unlocks exactly the selected item once");ui.Controller.CancelSelection();ui.Controller.ChooseCategory(PartKind.Bottle);await Frames(80);
        }
        static async Task VerifyTallAssemblyAndFlightPresentation(WorkshopSession s,Action<bool,string> check)
        {
            var table=s.Tabletop;var club=s.heightWorkshop;var saved=s.CaptureDesign();float before=table.Assembly.Scale;float height=WorkshopArt.VisibleModelBounds(table.Assembly.DisplayRoot.gameObject).size.y;
            var joint=s.shop.catalog.First(p=>p.id=="J01");s.progress.data.owned.Add("J01");
            check(club.Build.Add(joint,"root"),"Tall-assembly fixture adds a serial connector");string id=club.Build.Nodes.Last().instanceId;
            check(club.Build.Add(s.bottle.definition,id+"/upper"),"Tall-assembly fixture adds a second bottle without widening the rocket");await Frames(15);
            check(Mathf.Abs(table.Assembly.Scale-before)<.003f&&WorkshopArt.VisibleModelBounds(table.Assembly.DisplayRoot.gameObject).size.y>height*1.5f,"Doubling rocket height preserves assembly scale instead of shrinking the whole rocket");
            CaptureUsabilityDetail(s,"02-tall-assembly",table.Layout.assemblyAnchor.position+Vector3.up*.15f,new Vector3(.35f,.3f,-.6f),PresentationOutput,55);
            s.RestoreDesign(saved);await Frames(20);
            foreach(var name in new[]{"JRC/XR/Teleport Dissolve","JRC/XR/Tabletop Particle"}){var shader=Shader.Find(name);check(shader&&shader.isSupported&&!ShaderUtil.ShaderHasError(shader),"Presentation shader compiles: "+name);}
            var clip=new HeightMatchReplay{duration=3,peak=s.progress.data.best+5,origin=s.launchPosition,tracks=new[]{new HeightMatchTrack{id="root",definitionId="B01",partId="B01"}}};
            for(int i=0;i<=6;i++){float t=i*.5f;clip.frames.Add(new HeightMatchFrame{time=t,height=t<1.5f?t*20:Mathf.Max(0,(3-t)*20),poses=new[]{new HeightMatchPose{position=new Vector3(t*.12f,t<1.5f?t*20:(3-t)*20-.5f,0),rotation=Quaternion.Euler(0,0,t>2?60:0)}}});}
            clip.events.Add(new FlightEvent{kind="APOGEE",time=1.5f,height=clip.peak});clip.events.Add(new FlightEvent{kind="LANDED",time=3});
            int record=table.Effects.RecordCount;var flight=new XRTabletopFlight(s,table.Board,"solo","presentation verification",clip,-1,Color.white);
            try
            {
                flight.Render(0,50,false,true,s.rig.view,false);var start=flight.MarkerPosition;
                flight.Render(.5f,50,false,true,s.rig.view,false);var point=flight.MarkerPosition;flight.Render(.5f,500,false,true,s.rig.view,false);
                check(Vector3.Distance(point,flight.MarkerPosition)<.0001f&&Mathf.Approximately(flight.ModelDisplayScale,table.Layout.FlightModelScale),"Flight projection has a fixed coordinate scale and matches the launch-pad model scale");
                flight.Render(1,50,false,true,s.rig.view,false);flight.Render(1.5f,50,false,true,s.rig.view,false);
                check(table.Effects.RecordCount==record+1&&Vector3.Distance(table.Effects.LastPosition,flight.MarkerPosition)<.001f,"A record apogee emits one confetti effect at the displayed rocket position");
                check(flight.PresentationRoot.GetComponentsInChildren<LineRenderer>(true).All(l=>(l.name.StartsWith("Ascent airflow · ",StringComparison.Ordinal)||l.name=="Peak anchor")&&l.positionCount<=14)&&!flight.PresentationRoot.GetComponentsInChildren<Transform>(true).Any(n=>n.name=="Recorded peak"||n.name=="Numbered flight locator"||n.name=="Height guide"),"Flying rockets retain no trajectory lines, scale ticks or permanent locators; only short airflow and the temporary apogee tether are allowed");
                CaptureUsabilityDetail(s,"03-record-apogee",flight.MarkerPosition,new Vector3(.18f,.12f,-.35f),PresentationOutput,55);
                flight.Render(2,50,false,true,s.rig.view,false);flight.Render(2.5f,50,false,true,s.rig.view,false);flight.Render(3,50,true,true,s.rig.view,false);
                check(flight.RootPosition.y>=table.Layout.playSpaceAnchor.position.y-.003f&&flight.VisiblePartCount>0,"The descending rocket stays visible and its final geometry contacts the tabletop surface");
            }
            finally{flight.Dispose();}
            var burst=new HeightMatchReplay{duration=1,origin=s.launchPosition,tracks=clip.tracks,frames=clip.frames.Take(3).ToList(),events=new List<FlightEvent>{new FlightEvent{kind="BOTTLE_BURST",partId="B01",time=1}}};int count=table.Effects.BurstCount;var broken=new XRTabletopFlight(s,table.Board,"solo","burst verification",burst,-1,Color.white);
            try{broken.Render(0,50,false,true,s.rig.view,false);broken.Render(.5f,50,false,true,s.rig.view,false);broken.Render(1,50,false,true,s.rig.view,false);check(table.Effects.BurstCount==count+1&&Vector3.Distance(table.Effects.LastPosition,broken.MarkerPosition)<.001f,"Burst particles use the displayed bottle position and fire once");CaptureUsabilityDetail(s,"04-mapped-burst",broken.MarkerPosition,new Vector3(.18f,.12f,-.35f),PresentationOutput,55);}
            finally{broken.Dispose();}
            s.feedback.Flight.BottleBurst(s.bottle.transform.position,Color.white,Vector3.zero,Array.Empty<WorkshopPart>());
            check(s.feedback.Flight.ActiveFragments==0&&s.feedback.Flight.EffectHoldUntil-Time.unscaledTime<1.05f,"MR burst suppresses simulation-world debris and uses the short tabletop effect duration");
            await Frames(5);
        }
        static async Task VerifyTeleportTransfer(WorkshopSession s,Action<bool,string> check,Func<string,bool,Task> tap)
        {
            var table=s.Tabletop;var from=s.bottle.body.position;bool sawTransfer=false,sawShader=false,travel=false;int count=table.Effects.TeleportCount;
            var send=tap("primary",false);
            while(!send.IsCompleted||s.IsTransferring)
            {
                if(s.IsTransferring)
                {
                    sawTransfer=true;var p=s.bottle.body.position;travel|=Vector3.Distance(p,from)>.01f&&Vector3.Distance(p,s.launchPosition)>.01f;
                    sawShader|=table.Assembly.DisplayRoot.GetComponentsInChildren<Renderer>().Any(r=>r.sharedMaterials.Any(m=>m.shader.name=="JRC/XR/Teleport Dissolve"));
                }
                await Frames(1);
            }
            await send;check(sawTransfer&&!travel,"The physical rocket teleports between the bench and its calculated launch datum without an in-between path");
            check(sawShader&&table.Effects.TeleportCount>=count+2,"Loading the pad dissolves at the source and reappears at the destination with two tabletop effects");
        }
    }
}
#endif
