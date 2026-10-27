#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    // Editor-only integration checks exercise the same public operations used by controllers.
    public sealed class WorkshopPlayValidation : MonoBehaviour
    {
        [Serializable]class Report{public bool passed;public string error;public List<string> checks=new List<string>();public List<string> runtimeErrors=new List<string>();public float height;}
        bool stopWhenFinished;Report report=new Report();WorkshopSession s;ClubProgress original;float originalTime;bool rigEnabled;UnityEngine.UIElements.UIDocument[] documents;
        void Check(bool okay,string message){if(!okay)throw new Exception(message);report.checks.Add(message);}
        bool PartsFollowBottle(){foreach(var p in s.parts)if(p.attached&&p.definition.kind!=PartKind.Bottle&&Vector3.Distance(p.transform.position,s.bottle.transform.TransformPoint(p.assemblyPosition))>.01f)return false;return true;}
        void Log(string message,string trace,LogType type){if(type==LogType.Error||type==LogType.Exception)report.runtimeErrors.Add(message);}
        public void Begin(bool stopWhenFinished=true){this.stopWhenFinished=stopWhenFinished;Application.logMessageReceived+=Log;s=FindAnyObjectByType<WorkshopSession>();original=s.progress;originalTime=Time.timeScale;rigEnabled=s.rig.enabled;s.rig.enabled=false;documents=FindObjectsByType<UnityEngine.UIElements.UIDocument>();foreach(var doc in documents)doc.rootVisualElement.SetEnabled(false);StartCoroutine(Driver());}
        IEnumerator Driver()
        {
            var tests=Run();bool more=true;
            while(more)
            {
                object current=null;
                try{more=tests.MoveNext();if(more)current=tests.Current;}
                catch(Exception e){report.error=e.ToString();more=false;}
                if(more)yield return current;
            }
            Application.logMessageReceived-=Log;if(report.runtimeErrors.Count>0)report.error=(report.error??"")+string.Join("\n",report.runtimeErrors);report.passed=report.error==null;Directory.CreateDirectory("Builds/Validation");File.WriteAllText("Builds/Validation/play-validation.json",JsonUtility.ToJson(report,true));
            foreach(var doc in documents)if(doc)doc.rootVisualElement.SetEnabled(true);s.rig.enabled=rigEnabled;Time.timeScale=originalTime;s.progress=original;s.bestHeight=original.data.best;
            if(report.passed)Debug.Log("JRC PLAY VALIDATION PASS: "+report.checks.Count+" checks");else Debug.LogError("JRC PLAY VALIDATION FAIL: "+report.error);
            if(stopWhenFinished)UnityEditor.EditorApplication.isPlaying=false;
            Destroy(gameObject);
        }
        IEnumerator Run()
        {
            Check(s&&s.progress!=null,"Workshop booted with save service");s.ClearAssembly();s.phase=SessionPhase.Build;s.pressure=0;s.fill=.3f;s.liquid=WorkshopAssets.Active.liquids[0];
            var table=GameObject.Find("Kenney furniture/table");var tableBounds=WorkshopArt.VisualBounds(table);Check(tableBounds.size.x>2.64f&&tableBounds.size.x<2.66f,"Downloaded worktable has correct metre scale");
            string path=Path.GetFullPath("Builds/Validation/play-test-save.json");foreach(var ext in new[]{"",".bak",".tmp"})if(File.Exists(path+ext))File.Delete(path+ext);
            s.progress=new ClubProgress(path);s.bestHeight=0;Time.timeScale=4;
            // A restored player blueprint may supply extra or upgraded parts. Keep this
            // fixture deterministic without touching the player's persisted inventory.
            var supplied=new Dictionary<string,int>();
            for(int i=s.parts.Count-1;i>=0;i--)
            {
                var p=s.parts[i];string id=p.definition.id;
                int limit=id.StartsWith("04")?3:id.StartsWith("01")||id.StartsWith("03")||id.StartsWith("06")?1:0;
                supplied.TryGetValue(id,out int count);
                if(count>=limit){s.parts.RemoveAt(i);Destroy(p.gameObject);}else supplied[id]=count+1;
            }
            WorkshopPart Part(string prefix)=>s.parts.Find(p=>p.definition.id.StartsWith(prefix)&&!p.attached);
            var flow=s.GetComponent<WorkshopFlow>();flow.Refresh();
            Check(flow.primary.gameObject.activeSelf&&!flow.primary.Available&&flow.catalogRoot.activeSelf&&flow.gauge.activeSelf,"Incomplete rocket retains a disabled launch key, visible shelf and integrated gauge");
            flow.primary.Press(null);Check(s.phase==SessionPhase.Build&&!s.bottle,"Disabled launch key rejects a press");
            int visible=0;foreach(var p in s.parts)if(p.gameObject.activeSelf)visible++;
            Check(visible==6&&Part("01").IsGuided&&!Part("04").IsGuided,"Starter pieces remain visible while guidance selects only the bottle");
            Check(System.Linq.Enumerable.Any(s.shop.GetComponentsInChildren<WorkshopStockSample>(),p=>p.definition.kind==PartKind.Weight)&&System.Linq.Enumerable.All(s.shop.GetComponentsInChildren<WorkshopStockSample>(),p=>p.definition&&p.GetComponent<WorkshopDisplayItem>()&&p.GetComponent<Collider>()&&p.GetComponent<Collider>().isTrigger),"Lower shelf samples support inspect and physical taking");
            var supplies=FindObjectsByType<WorkshopLiquidContainer>();
            Check(supplies.Length==3&&System.Linq.Enumerable.All(supplies,c=>c.titleLabel&&c.formulaLabel&&c.titleLabel.text==c.definition.title)&&System.Linq.Enumerable.Distinct(System.Linq.Enumerable.Select(supplies,c=>c.titleLabel.text)).Count()==3,"Three supply bottles identify their actual liquid with distinct title labels");
            Check(System.Linq.Enumerable.All(supplies,c=>c.labelBand&&c.liquidVolume&&c.liquidSurface&&c.labelBand.sharedMaterial.color==c.definition.color&&c.liquidVolume.transform.localScale==Vector3.one&&c.liquidVolume.GetComponent<MeshFilter>().sharedMesh.bounds.size.y>.20f),"Supply liquids use metric volume, visible meniscus and distinct coloured labels");
            Check(flow.dashboard.IsBound,"UI Toolkit telemetry is bound to the CRT panel");
            var crt=flow.dashboard.GetComponent<WorkshopCRT>();var doc=flow.dashboard.document;
            Check(crt&&crt.Texture&&crt.Texture.IsCreated()&&doc.panelSettings.targetTexture==crt.Texture,"CRT owns an active offscreen RenderTexture");
            Check(doc.panelSettings.renderMode==UnityEngine.UIElements.PanelRenderMode.ScreenSpaceOverlay&&doc.panelSettings!=WorkshopAssets.Active.dashboardPrefab.GetComponent<UnityEngine.UIElements.UIDocument>().panelSettings,"CRT rendering is isolated from native shop panels");
            Check(crt.screen.sharedMaterial.shader.name=="JunkyardRocketClub/CRT Phosphor"&&crt.screen.GetComponent<MeshFilter>().sharedMesh.vertexCount>100,"Curved glass uses the CRT screen shader");
            yield return null;
            var root=doc.rootVisualElement;
            var data=UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.VisualElement>(root,"readout");
            var bar=UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.VisualElement>(root,"progress");
            var footer=UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.VisualElement>(root,"summary");
            Check(data.worldBound.yMax<=bar.worldBound.yMin&&bar.worldBound.yMax<=footer.worldBound.yMin,"CRT data, progress and summary occupy separate rows");
            Check(footer.worldBound.yMax<root.worldBound.yMax,"CRT summary fits within the screen");
            var sketch=UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.VisualElement>(root,"schematic");var fluidReadout=UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.VisualElement>(root,"fluid");
            Check(data.worldBound.xMax<=sketch.worldBound.xMin&&sketch.worldBound.xMax<=fluidReadout.worldBound.xMin,"CRT task, schematic and instrument columns remain separated");
            var fixtureKey=Instantiate(WorkshopAssets.Active.buttonPrefab).GetComponent<WorkshopButton>();fixtureKey.transform.SetParent(transform,false);int presses=0;fixtureKey.Configure(h=>presses++,s.feedback);
            Vector3 capRest=fixtureKey.cap.localPosition,labelRest=fixtureKey.label.transform.localPosition;Color sharedColor=fixtureKey.edge.sharedMaterial.color;
            fixtureKey.SetAvailable(false);fixtureKey.Press(null);Check(presses==0,"Unavailable control does not invoke its action");
            fixtureKey.SetAvailable(true);fixtureKey.Press(null);fixtureKey.Press(null);
            Check(presses==1&&fixtureKey.cap.localPosition.y<capRest.y,"Physical press depresses the cap and debounces repeat input");
            Check(fixtureKey.label.transform.localPosition==labelRest,"Printed key legend retains its position on the moving cap");
            fixtureKey.attention=true;yield return new WaitForSecondsRealtime(.25f);
            Check(Vector3.Distance(fixtureKey.cap.localPosition,capRest)<.001f&&fixtureKey.edge.sharedMaterial.color==sharedColor,"Spring returns fully and indicator feedback preserves shared material");
            yield return new WaitForSecondsRealtime(.1f);fixtureKey.transform.localScale=Vector3.one*.55f;Vector3 worldCapRest=fixtureKey.cap.position;fixtureKey.Press(null);
            Check(Mathf.Abs(Vector3.Distance(fixtureKey.cap.position,worldCapRest)-.018f)<.001f,"Scaled control retains its physical 18 mm press stroke");
            Destroy(fixtureKey.gameObject);
            Check(s.parts.TrueForAll(p=>p.definition.visualPrefab&&p.body&&p.grab),"Authored visual prefabs and physical interactables are supplied");
            var finBounds=WorkshopArt.VisualBounds(Part("04").transform.GetChild(0).gameObject);
            Check(finBounds.size.x>.13f&&finBounds.size.y>.16f,"Separated CC0 fin keeps full size and orientation");
            s.Preview(Part("01"));var ghost=WorkshopArt.VisualBounds(s.preview.GetChild(0).gameObject);
            var ghostRenderer=s.preview.GetChild(0).GetComponentInChildren<Renderer>(true);
            Check(s.preview.gameObject.activeSelf&&!s.preview.GetComponent<Renderer>().enabled&&ghost.size.y>.31f&&ghost.size.y<.33f&&ghostRenderer.sharedMaterial.color.a<.5f,"Snap ghost uses the translucent bottle silhouette at metre scale");
            Vector3 worldPosition=s.transform.position;s.feedback.Play("record",s.buildPosition+Vector3.up);
            Check(s.transform.position==worldPosition,"Spatial celebration does not move the workshop");
            foreach(var key in new[]{"grab","snap","pump","vent","count","launch","record","fail","tap"})Check(WorkshopAssets.Get<AudioClip>("Audio/"+key)!=null,"Feedback clip available: "+key);
            s.Mount();Check(s.phase==SessionPhase.Build,"Empty assembly cannot mount");
            Part("01").DesktopToggle();s.Mount();Check(s.phase==SessionPhase.Mounted,"Bottle alone can mount with its original neck outlet");s.Vent();while(s.IsTransferring)yield return null;
            // Pointer taps now open the component inspector. This physics fixture installs explicitly.
            s.TryInstall(Part("03"),true);s.TryInstall(Part("06"),true);for(int i=0;i<3;i++)s.TryInstall(Part("04"),true);
            Check(s.Evaluate().finCount==3&&s.Evaluate().stability>.65f,"Three evenly spaced fins are stable");
            flow.Refresh();Check(flow.primary.Available&&flow.primary.label.text=="发射","Bottle and nozzle expose one-action launch");
            var originalFill=s.fill;var originalPose=s.parts.Find(p=>p.attached&&p.definition.kind==PartKind.Fin).assemblyPosition;
            s.CycleWater();s.UndoDesign();Check(Mathf.Abs(s.fill-originalFill)<.001f,"Undo restores the previous liquid amount");
            var originalLiquid=s.liquid;s.SelectLiquid(WorkshopAssets.Active.liquids[1]);s.UndoDesign();Check(s.liquid==originalLiquid,"Undo restores the selected liquid profile");
            s.ResetDesign();Check(!s.bottle&&s.parts.TrueForAll(p=>!p.attached&&p.gameObject.activeSelf),"Reset returns all reusable pieces without hiding them");
            s.UndoDesign();Check(s.bottle&&s.Evaluate().finCount==3&&s.Evaluate().hasNozzle,"Undo restores the complete reset blueprint");
            Check(s.parts.Exists(p=>p.attached&&p.definition.kind==PartKind.Fin&&Vector3.Distance(p.assemblyPosition,originalPose)<.001f),"Undo retains actual attachment poses");
            flow.Refresh();Check(flow.undoButton.Available&&flow.resetButton.Available,"Near-hand undo and reset controls follow edit availability");
            var liquid=s.bottle.GetComponentInChildren<WorkshopBottleLiquid>();
            yield return new WaitForSecondsRealtime(.25f);
            Check(liquid&&Mathf.Abs(liquid.VisibleFraction-.30f)<.01f,"Glass bottle displays the selected 30 percent volume");
            float lowSurface=liquid.SurfaceHeight;s.fill=0;yield return new WaitForSecondsRealtime(.25f);
            Check(liquid.VisibleFraction<.003f,"Empty bottle clears the liquid instead of leaving a blue block");
            s.fill=.85f;yield return new WaitForSecondsRealtime(.60f);
            Check(liquid.SurfaceHeight>lowSurface&&liquid.SurfaceHeight<s.bottle.definition.height*.5f,"High fill raises a contained waterline inside the bottle");
            s.fill=.3f;yield return new WaitForSecondsRealtime(.35f);
            s.Mount();Check(s.phase==SessionPhase.Mounted,"Complete assembly mounts and freezes");
            while(s.IsTransferring)yield return null;yield return null;yield return null;Check(PartsFollowBottle(),"All attached parts move continuously onto the launch pad");
            Check(s.parts.TrueForAll(p=>p.gameObject.activeSelf),"Mounting preserves every physical item");
            s.pump.SampleStroke(.5f,null);s.pump.SampleStroke(.1f,null);Check(s.pressure==0,"Partial pump travel adds no pressure");
            s.pump.SampleStroke(.95f,null);s.pump.SampleStroke(.1f,null);float first=s.pressure;s.pump.SampleStroke(.1f,null);
            Check(first>0&&s.pressure==first,"Full stroke counted once; held bottom does not repeat");yield return new WaitForSecondsRealtime(.3f);
            s.pump.SampleStroke(.95f,null);s.pump.CancelStroke();s.pump.SampleStroke(.1f,null);Check(s.pressure==first,"Cancelled tracking stroke adds no pressure");
            for(int i=0;i<9;i++)s.AddPump();s.Launch();Check(s.phase==SessionPhase.Countdown,"Pressurised launch enters countdown");s.Launch();
            Check(s.phase==SessionPhase.Build&&s.pressure==0,"Countdown cancel vents and restores edit mode");
            flow.Refresh();Check(flow.gauge.activeSelf&&flow.secondary==null&&s.phase==SessionPhase.Build,"Cancelling restores edit controls while retaining the physical gauge");
            while(s.IsTransferring)yield return null;
            s.Mount();while(s.IsTransferring)yield return null;for(int i=0;i<10;i++)s.AddPump();s.Launch();
            float timeout=Time.realtimeSinceStartup+15;
            while(s.phase==SessionPhase.Countdown&&Time.realtimeSinceStartup<timeout)yield return null;
            flow.Refresh();Check(flow.primary.gameObject.activeSelf&&!flow.primary.Available,"Flying retains the launch control and prevents a second launch");
            Check(!s.CanUndo&&!s.CanReset,"Undo and reset cannot interrupt an active flight");
            Check(s.bottle.GetComponent<RocketPhysics>().IsLive&&!s.bottle.body.isKinematic&&s.bottle.body.useGravity,"Live rocket uses gravity and Rigidbody force integration");
            Check(s.feedback.Flight!=null&&s.CurrentReport!=null,"First flight uses measured flight feedback instead of a persistent trail");
            float launchY=s.bottle.body.position.y;yield return new WaitForSecondsRealtime(.2f);
            Check(s.bottle.body.position.y>launchY+.3f,"PhysX thrust lifts the rocket");
            while(s.phase!=SessionPhase.Result&&Time.realtimeSinceStartup<timeout)yield return null;
            Check(s.phase==SessionPhase.Result&&s.lastHeight>10,"Live physical flight lands and settles above starter target");
            Check(s.bottle.body.position.y<1.5f,"Result is reached after the rocket returns to ground");report.height=s.lastHeight;
            yield return new WaitForEndOfFrame();Check(PartsFollowBottle(),"Attached parts remain aligned after flight");
            yield return new WaitForSecondsRealtime(.25f);Check(liquid.VisibleFraction<.01f,"Flight consumes the visible water using the propulsion state");
            Check(s.progress.data.coins>0&&s.progress.data.goals>0,"Live result grants milestone rewards");
            flow.Refresh();Check(flow.primary.Available&&flow.primary.label.text==(s.CanContinueMission?"继续下一项":"返回拼装")&&flow.gauge.activeSelf,"Result offers blueprint retry without pressure controls");
            s.Retry();while(s.IsTransferring)yield return null;Check(s.CanEdit&&s.Evaluate().finCount==3&&s.Evaluate().hasNozzle&&s.pressure==0,"Retry retains blueprint and resets pressure");
            yield return new WaitForEndOfFrame();Check(PartsFollowBottle(),"Retry returns the complete visible rocket to the workbench");
            yield return new WaitForSecondsRealtime(.25f);Check(Mathf.Abs(liquid.VisibleFraction-.30f)<.01f,"Retry refills the retained bottle to the selected water volume");
            int before=s.parts.Count;s.shop.selected=Array.FindIndex(s.shop.catalog,p=>p.id.StartsWith("16"));s.shop.Take();
            Check(s.progress.Owns(s.shop.catalog[s.shop.selected])&&s.parts.Count==before+1,"Pointer supply permanently buys and installs one fin");
            s.Detach(s.parts.Find(p=>p.attached&&p.definition==s.shop.catalog[s.shop.selected]),true);
            s.SaveBlueprint();var loaded=new ClubProgress(path);Check(loaded.data.blueprint.Count==6&&loaded.Owns(s.shop.catalog[s.shop.selected]),"Blueprint and ownership survive reload");
            Check(s.shop.DisplayCount==6,"Bottle shelf displays all six full-scale models with compact identity tickets");
            foreach(var def in s.shop.catalog)Check(!string.IsNullOrEmpty(WorkshopShop.PartData(def))&&WorkshopShop.PartData(def).Contains("质量"),"Inspect data supplied: "+def.id);
            s.shop.ChooseCategory(PartKind.Nozzle);Check(s.shop.DisplayCount==4,"Category selection displays nozzle family together");
            s.shop.ChooseCategory(PartKind.Fin);Check(s.shop.DisplayCount==4,"Fin family retains four readable full-scale models per page");s.shop.Next();Check(s.shop.DisplayCount==2,"Second fin page exposes both remaining variants");
            s.shop.ChooseCategory(PartKind.Bottle);s.shop.Next();Check(s.shop.DisplayCount==6&&s.shop.page==0,"Complete bottle row wraps without creating a redundant second page");s.shop.Previous();
            var fin=s.parts.Find(p=>p.attached&&p.definition.kind==PartKind.Fin);s.Detach(fin);
            fin.transform.position=s.bottle.transform.TransformPoint(new Vector3(.040f,-.037f,.054f));fin.body.position=fin.transform.position;fin.transform.rotation=Quaternion.Euler(0,-53.47f,12);
            Check(s.TryInstall(fin)&&Mathf.Abs(fin.assemblyPosition.y+.037f)<.001f,"Fin accepts continuous height instead of a discrete slot");
            Check(Mathf.Abs(Mathf.Atan2(fin.assemblyPosition.z,fin.assemblyPosition.x)*Mathf.Rad2Deg-53.47f)<.1f,"Fin accepts a non-grid circumferential angle");
            s.SaveBlueprint();loaded=new ClubProgress(path);var stored=loaded.data.blueprint.Find(p=>p.id==fin.definition.id&&p.slot==fin.slot);
            Check(stored.freePose&&Vector3.Distance(stored.position,fin.assemblyPosition)<.001f,"Blueprint persists the actual free assembly pose");
            var freePosition=fin.assemblyPosition;var freeRotation=fin.assemblyRotation;s.ResetDesign();s.UndoDesign();
            Check(fin.attached&&Vector3.Distance(fin.assemblyPosition,freePosition)<.001f&&Quaternion.Angle(fin.assemblyRotation,freeRotation)<.01f,"Undo preserves non-grid azimuth, height and cant after reset");
            var cola=WorkshopAssets.Active.liquids[1];s.SelectLiquid(cola);s.fill=.3f;yield return new WaitForSecondsRealtime(.25f);
            Check(s.Evaluate().liquidDensity>1&&s.Evaluate().flowEfficiency<1,"Cola alters mass and discharge efficiency");
            var waterSpec=s.Evaluate();waterSpec.liquidDensity=1;waterSpec.flowEfficiency=1;var colaSpec=s.Evaluate();
            Check(new RocketFlight(colaSpec).CurrentMass>new RocketFlight(waterSpec).CurrentMass,"Liquid selection changes real flight mass");
            s.fill=0;s.Pour(cola,.15f);s.SaveBlueprint();Check(Mathf.Abs(s.fill-.15f)<.001f&&new ClubProgress(path).data.liquid=="cola","Pour and save retain liquid type and amount");
            foreach(var attached in s.parts.ToArray())if(attached.attached&&attached.definition.kind!=PartKind.Bottle&&attached.definition.kind!=PartKind.Nozzle)s.Detach(attached,true);
            flow.Refresh();Check(flow.primary.Available&&s.Evaluate().finCount==0,"Optional fins and nose do not gate experimentation");
            s.fill=.3f;flow.primary.Press(null);Check(s.phase==SessionPhase.Mounted&&s.autoPreparing,"One primary action starts transfer and automatic preparation");
            float quickTimeout=Time.realtimeSinceStartup+4;
            while(s.phase!=SessionPhase.Countdown&&Time.realtimeSinceStartup<quickTimeout)yield return null;
            Check(s.phase==SessionPhase.Countdown&&s.pressure>12,"One-action flight reaches countdown without mandatory pump strokes");
            float secondTimeout=Time.realtimeSinceStartup+12;while(s.phase!=SessionPhase.Result&&Time.realtimeSinceStartup<secondTimeout)yield return null;
            Check(s.phase==SessionPhase.Result,"One-action cola flight with optional fins absent still launches and lands");
            Check(s.CurrentReport!=null&&s.CurrentReport.completed&&s.CurrentReport.samples.Count>0,"Retry records measured feedback for the next real flight");
            s.Retry();while(s.IsTransferring)yield return null;
            s.liquid=WorkshopAssets.Active.liquids[0];
            int coins=s.progress.data.coins;s.Mount();while(s.IsTransferring)yield return null;for(int i=0;i<30;i++)s.AddPump();
            Check(s.phase==SessionPhase.Result&&s.lastHeight==0&&s.progress.data.coins==coins,"Overpressure bursts once and earns no coins");
            s.Retry();while(s.IsTransferring)yield return null;Check(s.CanEdit&&s.bottle.transform.GetChild(0).gameObject.activeSelf,"Burst recovery restores usable rocket");
            s.Vent();
            var loose=Part("16");loose.ReturnHome();loose.body.position=new Vector3(-.8f,1.45f,.15f);loose.body.isKinematic=false;loose.body.useGravity=true;
            yield return new WaitForSecondsRealtime(.35f);
            Check(loose.body.position.y<1.35f&&loose.body.position.y>.9f,"Released parts fall and collide with the authored workbench");
            loose.ReturnHome();
        }
    }
}
#endif
