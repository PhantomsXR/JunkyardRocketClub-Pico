#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed class WorkshopUXValidation:MonoBehaviour
    {
        [Serializable] sealed class Results {public bool passed;public string error;public List<string> checks=new List<string>();public List<FlightReport> flights=new List<FlightReport>();public List<string> runtimeErrors=new List<string>();public List<string> buttons=new List<string>();}
        Results result=new Results();WorkshopSession s;ClubProgress original;float oldTime;const string Folder="Builds/Validation/UX";
        void Check(bool value,string message){if(!value)throw new Exception(message);result.checks.Add(message);}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)result.runtimeErrors.Add(message);}
        public void Begin(){Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        IEnumerator Driver()
        {
            yield return null;yield return null;s=FindAnyObjectByType<WorkshopSession>();original=s.progress;oldTime=Time.timeScale;var stack=new Stack<IEnumerator>();stack.Push(Run());
            while(stack.Count>0){object item=null;bool more=false;try{more=stack.Peek().MoveNext();if(more)item=stack.Peek().Current;}catch(Exception e){result.error=e.ToString();stack.Clear();break;}if(!more){stack.Pop();continue;}if(item is IEnumerator child){stack.Push(child);continue;}yield return item;}
            Application.logMessageReceived-=Log;if(result.runtimeErrors.Count>0)result.error=(result.error??"")+string.Join("\n",result.runtimeErrors);
            result.passed=string.IsNullOrEmpty(result.error);Directory.CreateDirectory(Folder);File.WriteAllText(Folder+"/ux-validation.json",JsonUtility.ToJson(result,true));s.progress=original;Time.timeScale=oldTime;
            if(result.passed)Debug.Log("JRC UX PASS: "+result.checks.Count+" checks, "+result.flights.Count+" real flights");else Debug.LogError("JRC UX FAIL: "+result.error);
            UnityEditor.EditorApplication.isPlaying=false;
        }
        void Add(string prefix){var d=Array.Find(s.shop.catalog,x=>x.id.StartsWith(prefix));var p=WorkshopPart.Spawn(d,s,new Vector3(-2,1.2f,-1));Check(s.TryInstall(p,true),"Install "+prefix);}
        IEnumerator Land()
        {float until=Time.realtimeSinceStartup+20;while(s.phase!=SessionPhase.Result&&Time.realtimeSinceStartup<until)yield return null;Check(s.phase==SessionPhase.Result&&s.LastReport.landed,"Flight settles after a real contact landing");result.flights.Add(s.LastReport);}
        void CaptureCRT(WorkshopFlow flow,string file)
        {var rt=flow.dashboard.GetComponent<WorkshopCRT>().Texture;var old=RenderTexture.active;RenderTexture.active=rt;var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();File.WriteAllBytes(Folder+"/"+file+".png",image.EncodeToPNG());Destroy(image);RenderTexture.active=old;}
        void CaptureWorld(string file)
        {var camera=s.rig.view;var oldTarget=camera.targetTexture;var old=RenderTexture.active;var rt=new RenderTexture(1600,1000,24);camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var image=new Texture2D(1600,1000,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1600,1000),0,0);image.Apply();File.WriteAllBytes(Folder+"/"+file+".png",image.EncodeToPNG());camera.targetTexture=oldTarget;RenderTexture.active=old;rt.Release();Destroy(rt);Destroy(image);}
        IEnumerator Run()
        {
            Directory.CreateDirectory(Folder);foreach(var file in Directory.GetFiles(Folder,"*.json*"))File.Delete(file);string path=Path.GetFullPath(Folder+"/test-save.json");s.ClearAssembly();s.phase=SessionPhase.Build;s.pressure=0;s.progress=new ClubProgress(path);s.ReloadFlightReports();s.rig.enabled=false;s.bestHeight=0;Time.timeScale=4;
            var flow=s.GetComponent<WorkshopFlow>();flow.Refresh();yield return null;
            foreach(var button in FindObjectsByType<WorkshopButton>(FindObjectsSortMode.None))result.buttons.Add(button.name);
            Check(result.buttons.Count<=7,"Physical buttons are reduced to the original main keys, CRT keys and two rack controls");
            Check(flow.missionButton==null&&flow.designButton==null&&flow.angleButton==null&&flow.storeButton==null,"Task switching and added front-edge utility keys are absent");
            Check(!flow.primary.Available&&!s.shop.inspector.gameObject.activeSelf,"Empty stand has no launch action and no unsolicited fixed inspector");
            Add("01");s.fill=0;s.launchPower=.8f;s.launchAngle=0;s.liquid=WorkshopAssets.Active.liquids[0];flow.Refresh();
            Check(flow.primary.Available&&s.Evaluate().hasNozzle&&!s.HasCustomNozzle&&s.Evaluate().finCount==0,"Bottle alone exposes launch using its original neck; attachments are optional");
            s.QuickLaunch();yield return Land();Check(s.LastReport.HasFlight&&s.LastReport.design.pieces.Count==1,"Bottle-only trial produces real flight telemetry");Check(s.progress.data.activeMission==0&&!s.LastReport.missionSucceeded,"Uncompleted first task remains current");
            s.Retry();while(s.IsTransferring)yield return null;
            flow.dashboard.OpenMenu("调校");flow.Refresh();yield return null;
            var uv=flow.dashboard.ControlUV("发射角 0°  ›");Check(uv.x>=0&&flow.dashboard.ActivateAt(uv)&&s.launchAngle==5,"CRT ray coordinates activate the actual angle control");s.UndoDesign();Check(s.launchAngle==0,"Menu angle adjustment remains undoable");
            var screen=flow.dashboard.GetComponent<WorkshopCRT>().screen.GetComponent<WorkshopScreenInput>();Check(screen&&screen.GetComponent<MeshCollider>(),"CRT is a real interaction surface with mesh UV mapping");
            yield return null;flow.Refresh();var rayUV=flow.dashboard.ControlUV("发射角 0°  ›");var point=screen.transform.TransformPoint(new Vector3((rayUV.x-.5f)*.764f,(rayUV.y-.5f)*.573f,0));
            var ray=new Ray(point-screen.transform.forward*.15f,screen.transform.forward);
            Check(Physics.Raycast(ray,out var screenHit,.3f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide)&&screenHit.collider.GetComponent<WorkshopScreenInput>()==screen,"Actual physics ray reaches the CRT input surface");
            Check(screen.PressHit(screenHit)&&s.launchAngle==5,"Actual ray hit maps to the visible CRT angle button");s.UndoDesign();
            yield return new WaitForEndOfFrame();CaptureCRT(flow,"calibration-menu");
            flow.dashboard.ToggleMenu();s.fill=.3f;s.launchPower=.8f;s.ClearAssembly();Add("01");Add("03");Add("06");for(int i=0;i<3;i++)Add("04");
            s.CycleMission();Check(s.progress.data.activeMission==0,"Legacy task selection cannot skip ahead");
            s.QuickLaunch();yield return Land();Check(s.LastReport.missionSucceeded&&s.LastReport.missionId==WorkshopMission.All[0].id,"Current campaign task can be completed by a real trial");
            Check(s.progress.data.activeMission==0&&s.CanContinueMission,"Completed report stays visible before continuing");flow.Refresh();Check(flow.primary.label.text=="继续下一项","Primary action explicitly advances after success");
            s.RepeatFlight();yield return Land();Check(s.progress.data.activeMission==0&&s.LastReport.missionId==WorkshopMission.All[0].id&&s.RepeatSummary.Contains("2 次"),"Original-setup repetition retains the report task instead of skipping ahead");
            s.Retry();while(s.IsTransferring)yield return null;Check(s.progress.data.activeMission==1,"Continuing advances to the first unfinished task");
            var loaded=new ClubProgress(path);Check(loaded.data.activeMission==1,"Sequential progress survives reload");
            s.RestoreExhibit(0);Check(s.progress.data.activeMission==1,"Loading a prior successful design never rewinds the campaign task");s.UndoDesign();Check(s.progress.data.activeMission==1,"Undoing a loaded design leaves task progression unchanged");
            s.progress.data.activeMission=3;s.progress.Save();loaded=new ClubProgress(path);Check(loaded.data.activeMission==1,"Old arbitrary task selection migrates to the first unfinished task");s.progress.data.activeMission=1;
            var part=s.parts.Find(p=>p.attached&&p.definition.kind==PartKind.Fin);s.shop.Inspect(part.definition,part.transform);yield return null;
            var panel=s.shop.inspectorMotion;Check(panel&&panel.target==part.transform,"Inspector tracks the actual inspected object");panel.SetPinned(false);panel.RefreshPose(1);var before=panel.transform.position;
            part.transform.position+=Vector3.right*.2f;panel.RefreshPose(1);Check(Vector3.Distance(before,panel.transform.position)>.1f,"Moving the object moves its information card");part.SyncAssemblyPose();
            panel.SetPinned(true);before=panel.transform.position;panel.Track(s.bottle.transform);panel.RefreshPose(1);Check(Vector3.Distance(before,panel.transform.position)<.001f,"Pinned information stays in world space");
            panel.BeginDrag();panel.transform.position+=Vector3.up*.1f;panel.EndDrag();Check(panel.Pinned&&!panel.Dragging,"Header dragging repositions and pins the card");panel.SetPinned(false);panel.Track(part.transform);panel.RefreshPose(1);Check(Mathf.Abs(Vector3.Dot(panel.transform.up,Vector3.up))>.7f,"Inspector follows with a readable orientation and no roll");
            s.shop.DismissInspector();s.shop.Inspect(part.definition,part.transform);Check(!s.shop.inspector.gameObject.activeSelf,"Closing the card is not immediately undone by continuous hover");
            s.shop.ChooseCategory(PartKind.Bottle);yield return null;Check(s.shop.DisplayCount==6,"Original bottle shelf layout is retained");
            foreach(var item in FindObjectsByType<WorkshopDisplayItem>(FindObjectsSortMode.None))
            {var bounds=WorkshopArt.VisualBounds(item.gameObject);var collider=item.GetComponent<BoxCollider>();Check(collider&&collider.bounds.Contains(bounds.center),"Display hit area encloses the visible centre: "+item.definition.id);}
            flow.Refresh();yield return new WaitForEndOfFrame();CaptureWorld("workshop");
            s.shop.Inspect(s.bottle.definition,s.bottle.transform);panel.SetPinned(false);panel.RefreshPose(1);yield return new WaitForEndOfFrame();CaptureWorld("object-information");s.shop.DismissInspector();
            var can=FindAnyObjectByType<WorkshopLiquidContainer>();s.shop.InspectLiquid(can.definition,can.transform);panel.RefreshPose(1);Check(s.shop.inspector.liquidDefinition==can.definition&&panel.target==can.transform,"Liquid container information uses the same movable panel");s.shop.DismissInspector();
            s.pump.Use();Check(s.phase==SessionPhase.Mounted,"Using the physical pump loads a bottle without a separate menu step");while(s.IsTransferring)yield return null;float pressureBefore=s.pressure;s.pump.Use();Check(s.pressure>pressureBefore,"Using the pump after loading adds pressure");s.Vent();while(s.IsTransferring)yield return null;
            flow.dashboard.OpenMenu("方案");flow.Refresh();yield return new WaitForEndOfFrame();CaptureCRT(flow,"design-menu");
            Check(s.progress.data.activeMission==1,"All menu interactions preserve sequential task progress");
            flow.dashboard.ToggleMenu();s.QuickLaunch();yield return Land();Check(s.LastReport.missionSucceeded&&s.LastReport.missionId=="budget","Budget task is completed by actual flight without selecting a task");
            s.Retry();while(s.IsTransferring)yield return null;Check(s.progress.data.activeMission==2,"Second completion advances to payload task");
            Add("22");Add("22");s.QuickLaunch();yield return Land();Check(s.LastReport.missionSucceeded&&s.LastReport.retainedPayload>=.026f,"Payload task is completed by actual flight in sequence");
            s.Retry();while(s.IsTransferring)yield return null;Check(s.progress.data.activeMission==3,"Third completion advances to the ring task");
            foreach(var weight in s.parts.FindAll(p=>p.attached&&p.definition.kind==PartKind.Weight))s.Detach(weight,true);
            s.launchAngle=5;s.SaveBlueprint();s.QuickLaunch();yield return Land();Check(s.LastReport.missionSucceeded&&s.LastReport.events.Exists(e=>e.kind=="RING_PASSED"),"Final ring task completes in sequence with an actual swept crossing");
            s.Retry();while(s.IsTransferring)yield return null;Check(s.progress.CampaignCompleted&&s.progress.data.activeMission==3,"Finishing all tasks leaves the workshop available for further experiments");
            flow.Refresh();yield return new WaitForEndOfFrame();CaptureCRT(flow,"campaign-complete");
        }
    }
}
#endif
