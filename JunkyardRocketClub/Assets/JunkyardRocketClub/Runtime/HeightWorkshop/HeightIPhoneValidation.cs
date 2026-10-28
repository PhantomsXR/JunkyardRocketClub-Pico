#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed class HeightIPhoneValidation:MonoBehaviour
    {
        [Serializable] sealed class Report
        {public bool passed;public List<string> checks=new List<string>(),failures=new List<string>(),errors=new List<string>();}
        Report report=new Report();HeightWorkshop club;WorkshopSession session;ClubProgress original;VisualElement root;Action<int,int> resize;string folder;
        void Check(bool okay,string message){if(okay)report.checks.Add(message);else report.failures.Add(message);}
        static bool Inside(Rect a,Rect b)=>float.IsFinite(a.x)&&a.xMin>=b.xMin-1&&a.yMin>=b.yMin-1&&a.xMax<=b.xMax+1&&a.yMax<=b.yMax+1;
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)report.errors.Add(message);}
        public void Begin(Action<int,int> setSize){resize=setSize;Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        IEnumerator Settle(){club.UI.Refresh();for(int i=0;i<12;i++)yield return null;yield return new WaitForEndOfFrame();}
        void Press(string name)
        {
            var b=root.Q<Button>(name);Check(b!=null&&HeightWorkshopUI.Visible(b)&&b.enabledInHierarchy,"Visible command "+name);
            var commands=(Dictionary<Button,Action>)typeof(HeightWorkshopUI).GetField("commands",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(club.UI);
            if(b!=null&&commands.TryGetValue(b,out var action)){action();club.UI.Refresh();}
        }
        void Control(string name,Rect safe,string label)
        {
            var e=root.Q(name);Check(e!=null&&HeightWorkshopUI.Visible(e)&&Inside(e.worldBound,safe),label+" safe control "+name);
            if(e==null)return;var pick=root.panel.Pick(e.worldBound.center);Check(pick==e||e.Contains(pick),label+" hittable "+name);
        }
        void Capture(string name){var texture=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),texture.EncodeToPNG());Destroy(texture);}
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(1);club=FindAnyObjectByType<HeightWorkshop>();session=club.session;root=club.UI.Document.rootVisualElement;original=session.progress;
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/IPhoneDuoV8"));Directory.CreateDirectory(folder);
            session.progress=new ClubProgress(Path.Combine(Path.GetTempPath(),"jrc-iphone-"+Guid.NewGuid().ToString("N")+".json"),true);session.ClearAssembly();
            session.progress.data.owned=session.shop.catalog.Select(p=>p.id).ToList();session.progress.data.tutorialSkipped=true;
            club.Install(session.shop.catalog.First(p=>p.id=="B02"),1);club.Install(session.shop.catalog.First(p=>p.id=="P01"),1);
            var bottle=session.bottle;float fill=session.fill;int nodes=club.Build.Nodes.Count;
            var stack=new Stack<IEnumerator>();stack.Push(Run());
            while(stack.Count>0)
            {
                bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){report.failures.Add(e.ToString());break;}
                if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;
            }
            Check(session.bottle==bottle&&Mathf.Approximately(session.fill,fill)&&club.Build.Nodes.Count==nodes,"Resizing preserves rocket, liquid and assembly graph");
            club.UI.CloseMobileCategories();if(club.UI.ModalOpen)club.UI.CloseModal();club.UI.CancelSelection();club.UI.EditorSafeArea=null;WorkshopIOSDevice.EditorViewPoints=Vector2.zero;
            session.ClearAssembly();session.progress=original;Application.logMessageReceived-=Log;
            report.passed=report.failures.Count==0&&report.errors.Count==0;File.WriteAllText(Path.Combine(folder,"validation.json"),JsonUtility.ToJson(report,true));
            Debug.Log($"IPHONE DUO {(report.passed?"PASS":"FAIL")} {report.checks.Count} checks / {report.failures.Count} failures / {report.errors.Count} errors");UnityEditor.EditorApplication.isPlaying=false;
        }
        IEnumerator Run()
        {
            var pipeline=(UniversalRenderPipelineAsset)QualitySettings.renderPipeline;
            Check(pipeline&&pipeline.name.Contains("Phone pipeline instance")&&!pipeline.supportsCameraOpaqueTexture,"iPhone uses its own pipeline without unused opaque copy");
            Check(pipeline&&pipeline.msaaSampleCount==2&&pipeline.shadowCascadeCount==2,"iPhone keeps antialiased geometry and near soft shadows");
            var full=new Rect(0,0,2670,1878);var division=new Rect(0,900,2670,78);var usable=WorkshopIOSDevice.AvoidRegion(full,division);
            Check(!usable.Overlaps(division)&&Inside(usable,full)&&usable.width==full.width,"Division region chooses one unobstructed control pane");
            Check(WorkshopIOSDevice.AvoidRegion(full,new Rect(3000,0,20,20))==full,"Outside reserved region never shrinks content");
            foreach(var size in new[]{new Vector2Int(2034,1398),new Vector2Int(2670,1878),new Vector2Int(1878,2670),new Vector2Int(1335,1878)})
            {
                float high=WorkshopMobileQuality.IOSRenderScale(size.x,size.y,true,0,false),low=WorkshopMobileQuality.IOSRenderScale(size.x,size.y,true,2,true);
                Check(size.x*(float)size.y*high*high<=2400100&&low<high,"Scene pixel budget adapts to "+size+" and thermal limit");
                resize(size.x,size.y);WorkshopIOSDevice.EditorViewPoints=new Vector2(size.x/3f,size.y/3f);yield return Settle();
                Check(Screen.width==size.x&&Screen.height==size.y,"Uses current view dimensions "+size);
                foreach(float scale in new[]{1f,1.25f,1.5f})foreach(bool left in new[]{false,true})
                {
                    session.progress.data.uiScale=scale;session.progress.data.uiLeftHanded=left;
                    // Synthetic stress insets, not claimed as measured Duo safe-area values.
                    float edge=size.x==2034?240:size.x==1335?90:0;
                    club.UI.EditorSafeArea=new Rect(left?edge:0,63,size.x-edge,size.y-63);club.UI.CancelSelection();yield return Settle();
                    string label=size+" scale="+scale+" left="+left;var safe=root.Q("height-hud").worldBound;
                    foreach(string control in new[]{"settings-open","collection-open","camera-reset","undo","primary","category-menu"})Control(control,safe,label);
                    float pointHeight=root.Q("primary").worldBound.height/root.resolvedStyle.height*(size.y/3f);
                    Check(pointHeight>=44,label+" primary touch target >=44 UIKit points");
                    var shade=root.Q("scene-shade").worldBound;Check(Inside(root.worldBound,shade),label+" shade fills complete viewport");
                    if(scale==1&&!left)Capture(size.x+"x"+size.y+"-workshop");
                    Press("category-menu");yield return Settle();Check(Inside(root.Q("category-popover").worldBound,safe),label+" category popover fits");
                    foreach(var button in root.Q("categories").Children().OfType<Button>())Control(button.name,safe,label);
                    Press("category-Nozzle");club.UI.CancelSelection();yield return Settle();
                    club.UI.SelectFromPalette(session.shop.catalog.First(p=>p.id=="F01"));yield return Settle();
                    Control("placement-cancel",safe,label);Control("placement-targets",safe,label);Check(Inside(root.Q("placement-bar").worldBound,safe),label+" placement strip fits");
                    var bench=club.UI.BenchArea;Check(bench.width>0&&bench.height>0&&bench.xMin>=0&&bench.yMin>=0&&bench.xMax<=1.001f&&bench.yMax<=1.001f,label+" camera workspace stays in viewport");
                    Check(!HeightWorkshopUI.Visible(root.Q("remove-core"))&&!HeightWorkshopUI.Visible(root.Q("remove-module")),label+" install inspector hides stale removal actions");
                    if(scale==1&&!left)Capture(size.x+"x"+size.y+"-inspector");club.UI.CancelSelection();
                    Press("settings-open");yield return Settle();Check(Inside(root.Q("modal-dialog").worldBound,safe),label+" settings dialog fits");Control("modal-close",safe,label);club.UI.CloseModal();
                    club.Advance();yield return Settle();Check(club.Step==HeightStep.Power,label+" enters preparation");Control("primary",safe,label);Control("bench-back",safe,label);Check(Inside(root.Q("power-panel").worldBound,safe),label+" preparation panel fits");club.Back();yield return Settle();
                    Press("collection-open");yield return Settle();Check(Inside(root.Q("collection-panel").worldBound,safe),label+" blueprint library fits");Control("library-close",safe,label);Press("library-close");
                    var previousReport=session.LastReport;
                    var sample=new FlightReport{flightId="layout-only",peak=42.3f,previousBestHeight=30,earnedCoins=10,landed=true,completed=true,launchSpec=session.Evaluate(),design=session.CaptureDesign()};
                    sample.samples.Add(new FlightSample{time=0,height=0});sample.samples.Add(new FlightSample{time=2,height=42.3f});
                    typeof(WorkshopSession).GetProperty("LastReport").GetSetMethod(true).Invoke(session,new object[]{sample});session.phase=SessionPhase.Result;yield return Settle();
                    Check(Inside(root.Q("result-panel").worldBound,safe),label+" result page fits");Control("result-modify",safe,label);Control("retry-same",safe,label);
                    if(scale==1&&!left)Capture(size.x+"x"+size.y+"-result");
                    session.phase=SessionPhase.Build;typeof(WorkshopSession).GetProperty("LastReport").GetSetMethod(true).Invoke(session,new object[]{previousReport});yield return Settle();
                }
                if(size.x==2670)
                {
                    session.progress.data.uiScale=1;session.progress.data.uiLeftHanded=false;club.UI.EditorSafeArea=usable;yield return Settle();
                    var safe=root.Q("height-hud").worldBound;foreach(string name in new[]{"settings-open","primary","category-menu"})Control(name,safe,"Partially folded division");Capture("2670x1878-partial-fold-controls");
                }
            }
            WorkshopMobileQuality.Set(true);Check(Application.targetFrameRate==60,"Default quality targets 60 FPS");WorkshopMobileQuality.Set(false);Check(Application.targetFrameRate==30,"Battery quality targets 30 FPS");WorkshopMobileQuality.Set(true);
        }
    }
}
#endif
