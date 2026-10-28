#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed class HeightPlayLoopValidation:MonoBehaviour
    {
        [Serializable] sealed class Report{public bool passed;public List<string> checks=new List<string>(),errors=new List<string>();public string failure;}
        readonly Report result=new Report();WorkshopSession s;HeightWorkshop club;ClubProgress original;string folder;float originalTime;WorkshopLakeSurface lake;
        RocketPartDefinition D(string id)=>s.shop.catalog.First(d=>d.id==id);
        RocketFlight Model=>(RocketFlight)typeof(WorkshopSession).GetField("flight",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(s);
        void Check(bool valid,string message){if(!valid){Capture("failure");throw new Exception(message);}result.checks.Add(message);}
        void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)result.errors.Add(text);}
        public void Begin(){Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(.8f);s=FindAnyObjectByType<WorkshopSession>();club=s.heightWorkshop;original=s.progress;originalTime=Time.timeScale;lake=FindAnyObjectByType<WorkshopLakeSurface>();
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/PlayLoopV14/"+(club.UI.Touch?"Phone":"PC")));Directory.CreateDirectory(folder);
            s.progress=new ClubProgress(Path.Combine(Path.GetTempPath(),"jrc-loop-"+Guid.NewGuid().ToString("N")+".json"),true);s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();s.progress.data.tutorialSkipped=true;s.ClearAssembly();s.ReloadFlightReports();UnityEditor.SessionState.SetBool("JRC.TutorialFixtureBoot",false);Time.timeScale=2;
            var stack=new Stack<IEnumerator>();stack.Push(Run());while(stack.Count>0){bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){result.failure=e.ToString();break;}if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;}
            club.FlightCamera.ReturnToBench(true);club.UI.CloseModal();club.Tutorial.enabled=false;s.ClearAssembly();s.phase=SessionPhase.Build;s.progress=original;Time.timeScale=originalTime;Application.logMessageReceived-=Log;
            result.passed=result.failure==null&&result.errors.Count==0;File.WriteAllText(Path.Combine(folder,"validation.json"),JsonUtility.ToJson(result,true));Debug.Log("PLAY LOOP "+(result.passed?"PASS":"FAIL")+" "+result.checks.Count+" / "+result.failure);UnityEditor.EditorApplication.isPlaying=false;
        }
        void Press(string name)
        {
            var root=club.UI.Document.rootVisualElement;var b=root.Q<Button>(name);if(name=="install"&&!HeightWorkshopUI.Visible(b))b=root.Q("socket-layer").Query<Button>().ToList().First(x=>x.ClassListContains("chosen"));
            Check(b!=null&&HeightWorkshopUI.Visible(b)&&b.enabledInHierarchy,"UI command available: "+name+(b!=null&&HeightWorkshopUI.Visible(b)&&b.enabledInHierarchy?"":" [exists="+(b!=null)+", visible="+HeightWorkshopUI.Visible(b)+", enabled="+b?.enabledInHierarchy+", assembly="+club.CanAssemble+", phase="+s.phase+"]"));((Dictionary<Button,Action>)typeof(HeightWorkshopUI).GetField("commands",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(club.UI))[b]();club.UI.Refresh();
        }
        string Add(string id,string target="root",int count=1){Check(club.Build.Add(D(id),target,count),"Install "+id+" at "+target);return club.Build.Nodes.Last().instanceId;}
        void Core(string bottle="B02",bool nozzle=true)
        {s.ClearAssembly();s.phase=SessionPhase.Build;s.fill=0;s.pressure=0;s.liquid=WorkshopAssets.Active.liquids.First(l=>l.id=="water");Check(club.Install(D(bottle),1),"Prepare main bottle "+bottle);if(nozzle)Check(club.Install(D("P01"),1),"Prepare main nozzle");club.UI.CancelSelection();}
        void Fin(string target){club.UI.ChooseCategory(PartKind.Fin);Press("part-F01");Check(club.UI.SetAttachmentTarget(target),"Same fin material offers independent target "+target);Press("install");}
        IEnumerator WaitFor(Func<bool> done,string message,float seconds=8)
        {float until=Time.realtimeSinceStartup+seconds;while(!done()&&Time.realtimeSinceStartup<until)yield return null;Check(done(),message);}
        IEnumerator Launch(float pressure=42)
        {club.Advance();Check(club.CanAddPower,"Enter power preparation");club.SetFill(.3f);club.SetPressure(pressure);Check(club.CanMount,"Prepared rocket can mount");club.Advance();yield return WaitFor(()=>!s.IsTransferring,"Outbound pad transfer finishes");club.Advance();yield return WaitFor(()=>s.phase==SessionPhase.Flying||s.phase==SessionPhase.Result,"Countdown resolves into a flight or burst");}
        void Capture(string name){if(folder==null)return;var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());Destroy(image);}
        IEnumerator FrameLake(string name)
        {
            club.FlightCamera.ReturnToBench(true);var view=s.rig.view;var position=view.transform.position;var rotation=view.transform.rotation;float fov=view.fieldOfView;var root=club.UI.Document.rootVisualElement;root.style.visibility=Visibility.Hidden;
            view.transform.position=new Vector3(4.8f,1.3f,20.5f);view.transform.LookAt(new Vector3(2,.05f,23));view.fieldOfView=45;yield return new WaitForEndOfFrame();Capture(name);root.style.visibility=Visibility.Visible;view.transform.SetPositionAndRotation(position,rotation);view.fieldOfView=fov;
        }
        IEnumerator FrameWorkshop()
        {
            yield return null;var view=s.rig.view;var position=view.transform.position;var rotation=view.transform.rotation;float fov=view.fieldOfView;var root=club.UI.Document.rootVisualElement;root.style.visibility=Visibility.Hidden;
            view.transform.position=new Vector3(5,5.5f,-6);view.transform.LookAt(new Vector3(0,.9f,-.3f));view.fieldOfView=42;yield return new WaitForEndOfFrame();Capture("open-workshop");root.style.visibility=Visibility.Visible;view.transform.SetPositionAndRotation(position,rotation);view.fieldOfView=fov;for(int i=0;i<4;i++)yield return null;yield return new WaitForEndOfFrame();
        }
        IEnumerator DropTo(Vector3 position,bool water)
        {
            yield return WaitFor(()=>s.phase==SessionPhase.Flying&&Model.elapsed>.9f,"Rocket reaches the coast phase before controlled landing");
            Model.StopThrustAtContact();var body=s.bottle.body;body.position=position;s.bottle.transform.position=position;body.rotation=Quaternion.Euler(72,0,20);body.linearVelocity=Vector3.down*5;body.angularVelocity=new Vector3(.1f,.3f,0);Physics.SyncTransforms();
            yield return WaitFor(()=>water?s.bottle.GetComponent<RocketPhysics>().WaterContact:s.IsSettling||s.phase==SessionPhase.Result,(water?"Real rocket crosses the animated lake surface":"Real rocket contacts dry ground")+" (at "+body.position+", lake="+(lake?lake.name:"none")+")");
        }
        IEnumerator Run()
        {
            Check(lake&&lake.SurfaceVertices>2000,"Lake uses a subdivided deforming mesh");Check(!lake.GetComponents<Collider>().Any(c=>c.enabled),"Water is not a solid cylinder collision plane");
            var sample=new Vector3(3,0,22);Check(Mathf.Abs(lake.HeightAt(sample,1)-lake.HeightAt(sample,1.7f))>.0001f,"Water height moves with time");
            var shader=lake.GetComponent<Renderer>().sharedMaterial.shader;Check(shader.isSupported&&!UnityEditor.ShaderUtil.GetShaderMessages(shader).Any(m=>m.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error),"Lake shader is supported and has no compilation errors");
            var frame=GameObject.Find("OpenClubhouse");Check(frame&&frame.GetComponentsInChildren<MeshRenderer>().All(r=>r.name.StartsWith("Oak deck board")),"Canopy, frame and posts are absent while decking remains");
            Core();string joint=Add("J04"),upper=Add("B02",joint+"/upper");Add("P01",upper+"/bottom");Fin("root");Fin(upper+"/body");Check(s.Evaluate().finCount==6,"Same cardboard fin material exists on main and upper stages together");yield return FrameWorkshop();
            Fin("root");Check(s.Evaluate().finCount==6,"Editing the main fin group keeps upper fins");
            var design=s.CaptureDesign();Check(s.RestoreDesign(design)&&s.Evaluate().finCount==6,"Repeated material survives save/load");s.UndoDesign();Check(s.Evaluate().finCount==6,"Undo preserves the independently installed fin groups");
            Core(nozzle:false);joint=Add("J04");upper=Add("B02",joint+"/upper");Add("P01",upper+"/bottom");Check(club.Install(D("P01"),1),"Main nozzle can install after identical upper nozzle");Fin(upper+"/body");Fin("root");Check(s.Evaluate().finCount==6,"Same fin material installs in reverse stage order");
            Core();string parent="root";for(int i=0;i<4;i++){joint=Add("J01",parent=="root"?"root":parent+"/top");parent=Add("B01",joint+"/upper");Add("F01",parent+"/body",4);}Check(club.Install(D("F01"),4),"Main stage accessory limit is independent of sixteen upper fins");Check(s.Evaluate().finCount==20,"Five bodies retain twenty independently placed fins");
            Core("B01");int burst=s.feedback.Flight.BurstCount;float pressure=s.Evaluate().strength*1.28f;yield return Launch(pressure);Check(s.phase==SessionPhase.Result&&s.LastFailure=="BOTTLE BURST","Overpressure reaches the actual burst result path");yield return new WaitForSeconds(.1f);yield return new WaitForEndOfFrame();Check(s.feedback.Flight.BurstCount==burst+1&&s.feedback.Flight.ActiveFragments==10&&s.feedback.Flight.BurstParticles>0,"Burst produces PET fragments, pressure spray and a cue");Capture("pressure-burst");yield return new WaitForSeconds(.3f);Check(!s.bottle.Visual.gameObject.activeSelf,"Burst bottle stays hidden instead of reappearing next frame");yield return WaitFor(()=>club.FlightCamera.ResultsReady,"Burst effect is readable before camera returns");
            s.Retry();Check(!s.IsTransferring&&Vector3.Distance(s.bottle.body.position,s.buildPosition)<.001f,"Retry instantly prepares the design at the bench without flying back");Check(s.bottle.Visual.gameObject.activeSelf&&s.feedback.Flight.ActiveFragments==0,"Retry restores bottle appearance and clears burst debris");yield return new WaitForFixedUpdate();Check(Vector3.Distance(s.bottle.body.position,s.buildPosition)<.001f,"Retry remains at the bench on the next physics frame");
            Core();Check(club.Install(D("F01"),3),"Prepare reusable starter fins");club.Tutorial.Restart();s.progress.data.owned.Clear();yield return null;yield return Launch();Check(s.phase==SessionPhase.Flying,"Normal rocket launches");int impacts=lake.ImpactCount,waterCues=s.feedback.Flight.WaterImpactCount;yield return DropTo(new Vector3(2,1.4f,23),true);Check(lake.ImpactCount==impacts+1&&s.feedback.Flight.WaterImpactCount==waterCues+1,"Lake contact emits splash and expanding surface disturbance once");Check(s.CurrentReport.WaterLanding&&!s.bottle.body.isKinematic,"Water landing is recorded while the rocket remains physically free");yield return FrameLake("water-entry");yield return new WaitForSeconds(.65f);Check(s.bottle.body.position.y>-.35f,"Water drag and buoyancy keep the PET hull near the surface");yield return FrameLake("water-floating");yield return WaitFor(()=>s.phase==SessionPhase.Result,"Water landing settles into a completed flight");Check(s.LastReport.landed&&s.LastReport.WaterLanding&&s.LastReport.HasFlight,"Water landing preserves measured flight and valid settlement");Check(club.Tutorial.Step==5,"First flight asks for one more experiment without buying a material");
            yield return WaitFor(()=>club.FlightCamera.ResultsReady,"Water result camera returns");s.Retry();Check(!s.IsTransferring&&Vector3.Distance(s.bottle.body.position,s.buildPosition)<.001f,"Distant lake recovery does not animate the rocket through scenery");
            yield return Launch(38);yield return DropTo(new Vector3(2,1.4f,5.5f),false);yield return WaitFor(()=>s.phase==SessionPhase.Result,"Second controlled experiment lands");yield return WaitFor(()=>club.Tutorial.Step==6,"Second valid flight completes the tutorial even with zero purchased materials");Check(!club.Tutorial.Visible,"Completed tutorial panel is dismissed");yield return WaitFor(()=>s.progress.data.tutorialCompletionSeen,"Mastery feedback appears after spectator camera returns");var saved=new ClubProgress(s.progress.SavePath,true);Check(saved.data.tutorialStep==6&&saved.data.tutorialCompletionSeen,"Tutorial completion is persisted");yield return new WaitForSecondsRealtime(.45f);club.UI.Refresh();Check(club.UI.Document.rootVisualElement.Q<Label>("result-message").text.Contains("掌握"),"Result card visibly acknowledges mastery");yield return new WaitForEndOfFrame();Capture("tutorial-mastered");
            club.Tutorial.Restart();Check(club.Tutorial.Step==0&&!s.progress.data.tutorialCompletionSeen&&s.progress.data.tutorialFirstFlightId==null,"Explicit restart resets the tutorial as a new learning session");
        }
    }
}
#endif
