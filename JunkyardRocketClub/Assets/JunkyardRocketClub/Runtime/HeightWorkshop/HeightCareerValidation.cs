#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Phase=UnityEngine.InputSystem.TouchPhase;
namespace JunkyardRocketClub
{
    public sealed class HeightCareerValidation:MonoBehaviour
    {
        [Serializable] sealed class Scan {public string bottle,nozzle;public float fill,pressure,peak;}
        [Serializable] sealed class Outcome
        {public bool passed,mobile;public string error;public int width,height;public List<string> checks=new List<string>(),errors=new List<string>();public List<float> liveHeights=new List<float>();public List<Scan> scans=new List<Scan>();}
        Outcome result=new Outcome();HeightWorkshop club;WorkshopSession s;ClubProgress original;Mouse mouse;Touchscreen screen;
        float oldTime;string folder,saveFolder;InputSettings.BackgroundBehavior background;InputSettings.EditorInputBehaviorInPlayMode input;
        public void Begin(){Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)result.errors.Add(message);}
        void Check(bool condition,string message){if(!condition)throw new Exception(message);result.checks.Add(message);}
        IEnumerator Driver()
        {
            yield return null;yield return null;club=FindAnyObjectByType<HeightWorkshop>();s=club.session;original=s.progress;oldTime=Time.timeScale;
            result.mobile=s.rig.touch;result.width=Screen.width;result.height=Screen.height;folder="Builds/Validation/HeightCareer/"+(result.mobile?(Screen.width/(float)Screen.height>2?"MobileWide":"Mobile"):"PC");Directory.CreateDirectory(folder);saveFolder=Path.Combine(folder,"runs",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(saveFolder);
            background=InputSystem.settings.backgroundBehavior;input=InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if(result.mobile)screen=InputSystem.AddDevice<Touchscreen>("Height career touch validation");else mouse=InputSystem.AddDevice<Mouse>("Height career mouse validation");
            // Let the runtime panel bind the newly added device before the first pointer action.
            for(int warm=0;warm<4;warm++)yield return null;yield return new WaitForSecondsRealtime(.2f);
            var stack=new Stack<IEnumerator>();stack.Push(Run());
            while(stack.Count>0)
            {
                bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){result.error=e.ToString();break;}
                if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;
            }
            s.progress=original;Time.timeScale=oldTime;if(mouse!=null)InputSystem.RemoveDevice(mouse);if(screen!=null)InputSystem.RemoveDevice(screen);
            InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=input;Application.logMessageReceived-=Log;
            result.passed=result.error==null&&result.errors.Count==0;File.WriteAllText(folder+"/validation.json",JsonUtility.ToJson(result,true));
            Debug.Log("HEIGHT CAREER "+(result.mobile?"MOBILE":"PC")+" "+(result.passed?"PASS":"FAIL")+" / "+result.checks.Count+" checks / "+result.error);
            UnityEditor.EditorApplication.isPlaying=false;
        }
        RocketPartDefinition D(string id)=>s.shop.catalog.First(d=>d.id==HeightPartCatalog.MigrateId(id)||d.id.StartsWith(id));
        string Fresh(string name)
        {return Path.GetFullPath(saveFolder+"/height-"+name+".json");}
        IEnumerator Tap(string name)
        {
            club.UI.Refresh();var target=club.UI.Document.rootVisualElement.Q<Button>(name);Check(target!=null&&HeightWorkshopUI.Visible(target)&&target.enabledInHierarchy,"Visible native action: "+name);target.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(target);yield return new WaitForEndOfFrame();var p=club.UI.ButtonScreenPoint(name);result.checks.Add("Tap "+name+" "+p+" screen "+Screen.width+"x"+Screen.height+" root "+club.UI.Document.rootVisualElement.worldBound+" picked "+target.panel.Pick(target.worldBound.center));target.RegisterCallback<PointerDownEvent>(e=>result.checks.Add("Down "+name+" "+e.position));target.RegisterCallback<PointerUpEvent>(e=>result.checks.Add("Up "+name+" "+e.position));
            if(result.mobile)
            {
                InputSystem.QueueStateEvent(screen,new TouchState{touchId=1,phase=Phase.Began,position=p,pressure=1});yield return null;yield return null;
                InputSystem.QueueStateEvent(screen,new TouchState{touchId=1,phase=Phase.Ended,position=p,pressure=0});yield return null;yield return null;
            }
            else
            {
                InputSystem.QueueStateEvent(mouse,new MouseState{position=p});yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=p,buttons=1});yield return null;yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=p});yield return null;yield return null;
            }
        }
        void Capture(string name){var texture=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(folder+"/"+name+".png",texture.EncodeToPNG());Destroy(texture);}
        IEnumerator WaitTransfer(){float until=Time.realtimeSinceStartup+5;while(s.IsTransferring&&Time.realtimeSinceStartup<until)yield return null;yield return null;Check(!s.IsTransferring,"Rocket transfer completes");}
        IEnumerator Fly()
        {
            float until=Time.realtimeSinceStartup+25;bool captured=false,viewChecked=false,settlingObserved=false,settlingDynamic=true;float settleDistance=0;Vector3? lastSettlePosition=null;int frames=0;bool centered=true;string firstBad=null;
            while(s.phase!=SessionPhase.Result&&Time.realtimeSinceStartup<until)
            {
                yield return new WaitForEndOfFrame();if(s.phase!=SessionPhase.Flying)continue;
                if(s.IsSettling){settlingObserved=true;settlingDynamic&=!s.bottle.body.isKinematic;if(lastSettlePosition.HasValue)settleDistance+=Vector3.Distance(lastSettlePosition.Value,s.bottle.body.position);lastSettlePosition=s.bottle.body.position;}
                frames++;if(!viewChecked&&frames>=4){float speed=Time.timeScale;Time.timeScale=1;yield return new WaitForSecondsRealtime(.2f);yield return Tap("view-wide");Check(club.FlightCamera.Wide,"Native spectator action switches camera to wide view");yield return Tap("view-follow");Check(!club.FlightCamera.Wide,"Native spectator action returns to follow view");Time.timeScale=speed;viewChecked=true;yield return new WaitForEndOfFrame();}var p=club.FlightCamera.RocketViewport;bool inFrame=p.z>0&&p.x>.1f&&p.x<.9f&&p.y>.08f&&p.y<.92f;if(!inFrame&&firstBad==null){firstBad=p+" frame="+frames+" height="+s.LiveHeight+" wide="+club.FlightCamera.Wide+" camera="+s.rig.view.transform.position;Capture("camera-outside");}centered&=inFrame;
                if(!captured&&s.LiveHeight>10){captured=true;Capture("03-flight");}
                float pressure=club.PreparedPressure,fill=s.fill;int parts=s.parts.Count(x=>x.attached);
                Check(!club.Pump()&&!club.SetFill(.8f)&&!club.Install(D("04"),4),"Flight rejects pressure, water and assembly edits");
                if(frames>2)Check(club.PreparedPressure==pressure&&s.fill==fill&&s.parts.Count(x=>x.attached)==parts,"Spectator input preserves launch configuration");
                // Record these invariants once; avoid a report entry for every rendered frame.
                if(frames>2){result.checks.RemoveAt(result.checks.Count-1);result.checks.RemoveAt(result.checks.Count-1);}
            }
            Check(s.phase==SessionPhase.Result&&s.LastReport.HasFlight&&s.LastReport.landed,"Live rigidbody simulation lands and records a trajectory");
            var contact=s.LastReport.events.FirstOrDefault(e=>e.kind=="GROUND_CONTACT");var landed=s.LastReport.events.First(e=>e.kind=="LANDED");Check(contact!=null&&landed.time-contact.time>=.30f&&landed.time-contact.time<1.9f,"Ground contact precedes settlement; bounce and roll remain live before results");
            Check(settlingObserved&&settlingDynamic&&settleDistance>.001f,"Rigidbody remains dynamic and moves after contact before settlement");
            Check(frames>5&&centered,"Spectator camera keeps the rocket readable on this platform "+firstBad);result.liveHeights.Add(s.lastHeight);
            until=Time.realtimeSinceStartup+4;while(!club.FlightCamera.ResultsReady&&Time.realtimeSinceStartup<until)yield return null;
            Check(club.FlightCamera.ResultsReady,"Spectator camera returns to workshop after landing");club.UI.Refresh();yield return new WaitForEndOfFrame();
            var button=club.UI.Document.rootVisualElement.Q<Button>("retry-same");var footer=club.UI.Document.rootVisualElement.Q<Button>("primary");
            Check(HeightWorkshopUI.Visible(button)&&button.worldBound.yMax<club.UI.Document.rootVisualElement.resolvedStyle.height&&button.worldBound.yMin>0,"Result actions remain inside the visible screen");yield return new WaitForSecondsRealtime(.25f);yield return new WaitForEndOfFrame();Capture("04-result");
        }
        IEnumerator PolishLiquids()
        {
            var environment=s.GetComponentsInChildren<Transform>(true);
            var trees=environment.Where(t=>t.name.StartsWith("LayeredPine")||t.name.StartsWith("Kenney nature/tree_")).ToArray();
            Check(trees.Length>0&&trees.All(t=>t.gameObject.activeInHierarchy)&&!environment.Any(t=>t.name.StartsWith("PBR oak · ")),"Original authored trees stay active without generated oak replacements");
            var liquid=s.bottle.GetComponentInChildren<WorkshopBottleLiquid>();Check(liquid!=null,"Bottle includes conserved contained-liquid surface");
            foreach(string shaderName in new[]{"JunkyardRocketClub/Polished PET","JunkyardRocketClub/Contained Liquid PBR"})
            {var shader=Shader.Find(shaderName);Check(shader&&shader.isSupported&&!UnityEditor.ShaderUtil.GetShaderMessages(shader).Any(m=>m.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error),"PBR shader compiles: "+shaderName);}
            var rotation=s.bottle.transform.rotation;var field=club.UI.Document.rootVisualElement.Q("liquid-kind");Check(field!=null&&field.Query<Button>().ToList().Count==3,"Native preparation offers water, cola and soda");
            foreach(var kind in WorkshopAssets.Active.liquids)
            {
                if(s.liquid!=kind)club.SetPressure(8);yield return Tap("liquid-"+kind.id);Check(s.liquid==kind&&club.PreparedPressure==0,"Liquid choice applies density and vents pressure: "+kind.id);
                foreach(float angle in new[]{0f,90f,180f})
                {
                    s.bottle.transform.rotation=rotation*Quaternion.Euler(0,0,angle);yield return new WaitForSeconds(.42f);yield return new WaitForEndOfFrame();
                    Check(liquid.SurfaceVertexCount>3&&Mathf.Abs(liquid.SampledVolumeFraction-.3f)<.015f&&Vector3.Dot(liquid.WorldSurfaceNormal,Vector3.up)>.90f,"Contained "+kind.id+" preserves volume and horizontal surface at "+angle+" degrees");
                }
                s.bottle.transform.rotation=rotation;yield return new WaitForSeconds(.25f);
                var adapter=club.GetComponent<HeightWorkshopInput>();adapter.enabled=false;var view=s.rig.view;var position=view.transform.position;var cameraRotation=view.transform.rotation;float fov=view.fieldOfView;var root=club.UI.Document.rootVisualElement;root.style.visibility=Visibility.Hidden;
                var center=s.bottle.transform.position;view.transform.position=center+new Vector3(.28f,.10f,-.44f).normalized*Mathf.Max(.6f,s.bottle.definition.height*2.15f);view.transform.LookAt(center);view.fieldOfView=38;
                yield return new WaitForEndOfFrame();Capture("liquid-"+kind.id);view.transform.SetPositionAndRotation(position,cameraRotation);view.fieldOfView=fov;root.style.visibility=Visibility.Visible;adapter.enabled=true;yield return null;yield return new WaitForEndOfFrame();
            }
            yield return Tap("liquid-water");s.bottle.transform.rotation=rotation;
            foreach(float fill in new[]{0f,.05f,.85f,.3f})
            {club.SetFill(fill);yield return new WaitForSeconds(.38f);yield return new WaitForEndOfFrame();Check(Mathf.Abs(liquid.VisibleFraction-fill)<.005f&&(fill==0||liquid.SurfaceVertexCount>3&&Mathf.Abs(liquid.SampledVolumeFraction-fill)<.015f),"Empty, low and maximum permitted fill render correctly: "+fill);}
            club.UI.Refresh();yield return new WaitForEndOfFrame();
        }
        IEnumerator ResultScaleCheck()
        {
            if(!HeightWorkshopUI.Visible(club.UI.Document.rootVisualElement.Q("result-extra")))yield return Tap("result-details");
            foreach(float scale in new[]{1.25f,1.5f})
            {
                s.progress.data.uiScale=scale;club.UI.Refresh();yield return null;yield return null;yield return new WaitForEndOfFrame();
                var root=club.UI.Document.rootVisualElement;foreach(string name in new[]{"result-modify","retry-same"})
                {var b=root.Q<Button>(name);Check(HeightWorkshopUI.Visible(b)&&b.worldBound.xMin>=0&&b.worldBound.xMax<=root.resolvedStyle.width+.5f&&b.worldBound.yMin>=0&&b.worldBound.yMax<=root.resolvedStyle.height+.5f,"Result action fits at "+scale+": "+name);}
                Check(root.Q<Button>("retry-same").worldBound.yMin>=root.Q<Button>("result-save").worldBound.yMax-.5f,"Enlarged result footer actions do not overlap at "+scale);Capture("result-scale-"+scale.ToString("F2"));
            }
            s.progress.data.uiScale=1;club.UI.Refresh();yield return null;yield return new WaitForEndOfFrame();
        }
        IEnumerator Run()
        {
            Check(!WorkshopPlatform.WantsXR&&s.rig.touch==result.mobile,"PC and phone start without XR initialization");
            var economy=new ClubProgress(Fresh("economy"),true);int initial=economy.data.coins;
            int first=economy.SettleHeight("one",25,true);int bank=economy.data.coins;
            Check(first>100&&economy.data.goals==2&&economy.data.best==25,"First height clears configured milestones and pays record improvement");
            Check(economy.SettleHeight("one",25,true)==0&&economy.data.coins==bank,"Duplicate run cannot pay twice");
            Check(economy.SettleHeight("two",25,true)==HeightCareerRules.Active.launchGrant,"Same height grants no new record or milestone money");
            for(int i=0;i<8;i++)economy.SettleHeight("farm"+i,0,false);
            Check(economy.SettleHeight("capped",25,true)==0,"Repeated failure and repeat designs exhaust the finite launch grant");
            bank=economy.data.coins;Check(economy.SettleHeight("nan",float.NaN,true)==0&&economy.data.coins==bank,"Invalid height cannot corrupt wallet or record");
            economy.data.coins=1000;Check(!economy.Buy(D("12")),"Money alone cannot bypass a material's height unlock");
            Check(economy.Buy(D("16")),"Reached milestone permits permanent material unlock");bank=economy.data.coins;
            Check(economy.Buy(D("16"))&&economy.data.coins==bank,"Repeated installation rights never consume more coins");
            economy.Save();var reloaded=new ClubProgress(economy.SavePath,true);Check(reloaded.Owns(D("16"))&&reloaded.data.best==25,"Purchases and milestones persist across reload");
            string migration=Fresh("migration");File.WriteAllText(migration,JsonUtility.ToJson(new ClubSave{best=50,coins=123,padLevel=4,chemicalUnlocked=true}));
            var migrated=new ClubProgress(migration,true);Check(migrated.data.coins==123&&migrated.data.goals==3&&migrated.SettleHeight("old",50,true)==3,"Old progression migrates without losing coins or regranting milestones");
            foreach(var bottle in new[]{"01","02","10"})foreach(var nozzle in new[]{"06","07","20"})foreach(float fill in new[]{.15f,.3f,.5f})foreach(float ratio in new[]{.6f,.85f,1.1f})
            {
                var b=D(bottle);var n=D(nozzle);var f=D("04");var spec=new RocketSpec{hasNozzle=true,dryMass=b.mass+n.mass+3*f.mass,capacityLitres=b.capacity,fill=fill,pressure=b.strength*ratio,strength=b.strength,nozzleArea=n.nozzleArea,drag=b.drag+3*f.drag,stability=.8f};
                float Sim(){var run=new RocketFlight(spec);for(int i=0;i<3000&&!run.finished;i++)run.Step(HeightCareerRules.Active.fixedStep);return run.peak;}
                float peak=Sim();if(Mathf.Abs(peak-Sim())>.0001f)throw new Exception("Non-repeatable fixed-step physics");
                result.scans.Add(new Scan{bottle=bottle,nozzle=nozzle,fill=fill,pressure=spec.pressure,peak=peak});
            }
            Check(result.scans.Count==81&&result.scans.Max(x=>x.peak)>25,"81 design configurations repeat deterministically and reach early height targets");
            s.ClearAssembly();s.progress=new ClubProgress(Fresh("live"),true);s.ReloadFlightReports();s.bestHeight=0;s.fill=0;s.pressure=0;s.launchAngle=0;s.liquid=WorkshopAssets.Active.liquids.First(d=>d.id=="water");
            Check(!club.PrimaryAvailable,"An empty assembly cannot advance");club.UI.Select(D("01"));yield return Tap("install");
            Capture("00-install");Check(s.bottle&&s.bottle.definition==D("01")&&!club.PrimaryAvailable,"Native screen pointer installs bottle and requires a nozzle. Actual="+(s.bottle?s.bottle.definition.id:"none")+" notice="+s.Notice);
            club.UI.Select(D("06"));yield return Tap("install");Check(club.PrimaryAvailable,"Valid bottle plus nozzle passes assembly checks");
            club.UI.Select(D("04"));yield return Tap("install");Check(s.parts.Count(p=>p.attached&&p.definition.kind==PartKind.Fin)==3,"Screen pointer installs a symmetric three-fin group");
            yield return Tap("undo");Check(s.parts.Count(p=>p.attached&&p.definition.kind==PartKind.Fin)==0,"Symmetric group undoes as one edit");club.UI.Select(D("04"));yield return Tap("install");club.UI.Select(D("04"));
            yield return new WaitForEndOfFrame();
            Check(club.UI.BlocksPointer(club.UI.ButtonScreenPoint("install")),"Screen panels block world gestures on both mouse and touch");
            var adapter=club.GetComponent<HeightWorkshopInput>();Check(!adapter.PointerDown(99,club.UI.ButtonScreenPoint("install")),"A UI press never starts a world drag");
            yield return new WaitForSecondsRealtime(.22f);yield return new WaitForEndOfFrame();Capture("01-assembly");
            club.UI.SelectInstance(s.bottle);yield return Tap("selection-close");yield return new WaitForSecondsRealtime(.22f);yield return new WaitForEndOfFrame();Capture("01a-workshop");yield return Tap("primary");Check(club.Step==HeightStep.Power&&!club.CanAssemble,"Assembly completion enters shared power preparation");if(result.mobile)yield return Tap("water-tab");yield return Tap("fill");
            Check(s.fill==.3f&&s.liquid.id=="water","Native screen pointer prepares water propulsion");
            yield return PolishLiquids();
            if(result.mobile){yield return Tap("preflight-checks");yield return Tap("pump-extra");yield return Tap("modal-close");}else yield return Tap("pump");yield return Tap("more-water");Check(Mathf.Abs(s.fill-.4f)<.001f&&club.PreparedPressure==0,"Changing water amount releases the previous charge");yield return Tap("less-water");
            if(result.mobile)yield return Tap("preflight-checks");for(int i=0;i<6;i++)yield return Tap(result.mobile?"pump-extra":"pump");if(result.mobile){yield return Tap("modal-close");yield return Tap("pressure-tab");}Check(club.PreparedPressure==48&&club.CanMount,"Shared pump commands produce a valid launch charge");
            var snapshot=s.CaptureDesign();Check(snapshot.version==1&&snapshot.preparedPressure==48,"Versioned blueprint captures actual pressure and water");
            Check(!club.LoadChemical()&&!club.AddMentos(),"Retired chemical and candy boosts are unavailable");
            club.SetPressure(s.Evaluate().strength*1.26f);yield return Tap("primary");Check(club.UI.ModalOpen&&s.phase==SessionPhase.Build,"First dangerous launch explains risk before mounting");yield return Tap("modal-close");Check(s.phase==SessionPhase.Build,"Cancelling danger confirmation preserves preparation");club.SetPressure(48);
            club.UI.Refresh();club.UI.Document.rootVisualElement.Q<ScrollView>("power-scroll").verticalScroller.value=0;yield return new WaitForSecondsRealtime(.22f);yield return new WaitForEndOfFrame();Capture("02-power");yield return Tap("primary");yield return WaitTransfer();yield return Tap("primary");
            Check(s.phase==SessionPhase.Countdown&&!s.CanEdit,"Countdown locks the launch design");yield return Tap("countdown-cancel");yield return WaitTransfer();Check(s.phase==SessionPhase.Build&&club.Step==HeightStep.Power&&club.PreparedPressure==0,"Native countdown cancellation returns to safe pressure preparation");club.SetPressure(48);yield return Tap("primary");yield return WaitTransfer();yield return Tap("primary");
            Time.timeScale=3;yield return Fly();float firstPeak=s.lastHeight;string firstId=s.LastReport.flightId;bank=s.progress.data.coins;
            Check(s.progress.SettleHeight(firstId,s.lastHeight,true)==0&&s.progress.data.coins==bank,"Live flight settlement is idempotent");
            yield return ResultScaleCheck();yield return Tap("result-save");yield return Tap("library-save");Check(club.Library.Designs.Last().preparedPressure==48,"Result saves the actual launch blueprint to the named library");
            yield return Tap("retry-same");yield return WaitTransfer();Check(club.Step==HeightStep.Power&&Mathf.Abs(s.fill-.3f)<.001f&&club.PreparedPressure==48,"Original-design retry preserves parts, water and pressure");
            yield return Tap("primary");yield return WaitTransfer();yield return Tap("primary");yield return Fly();
            Check(Mathf.Abs(s.lastHeight-firstPeak)<Mathf.Max(.5f,firstPeak*.03f),"Repeated live blueprint reaches approximately the same measured peak");
            yield return Tap("result-modify");yield return WaitTransfer();Check(club.CanAssemble,"Modify action returns the same rocket to assembly");
            yield return Tap("settings-open");yield return Tap("design-save");yield return Tap("design-copy");yield return Tap("modal-close");Check(s.progress.data.selectedDesign==1&&s.progress.data.designs[0].saved&&s.progress.data.designs[1].saved,"Duplicate preserves original blueprint in the other slot");
            var invalid=s.SelectedDesign.Copy();invalid.version=99;Check(!s.RestoreDesign(invalid)&&s.bottle,"Unsupported blueprint version is rejected without clearing construction");
            yield return Tap("settings-open");yield return Tap("design-load");Check(club.PreparedPressure==48&&s.CurrentMatchesSaved,"Loading a blueprint restores its pressure and water setup");
            Check(File.Exists(Path.Combine(Path.GetDirectoryName(s.progress.SavePath),"height-flight-reports.json")),"Height experiment archive is separate from legacy campaign reports");
        }
    }
}
#endif
