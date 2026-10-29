#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed class HeightMediaRepairValidation:MonoBehaviour
    {
        [Serializable]sealed class Result{public bool passed;public string failure,video;public List<string> checks=new List<string>(),errors=new List<string>(),renderDiagnostics=new List<string>();}
        sealed class BackpressureWriter:IHeightHighlightAsyncVideo
        {
            public int frames,retries,polls;public bool disposed,complete;readonly string path;readonly bool fail;
            public BackpressureWriter(string file,bool broken=false){path=file;fail=broken;File.WriteAllText(path,"test-only asynchronous writer fixture");}
            public void Frame(Texture2D t,float[] pcm)=>throw new Exception("Blocking frame path must not be used");
            public bool TryFrame(Texture2D t,float[] pcm){if(fail)throw new IOException("injected encoder failure");if(retries++%2==0)return false;frames++;return true;}
            public void Complete(){complete=true;}
            public bool Completed=>complete&&++polls>4;
            public void Dispose(){disposed=true;}
        }
        Result result=new Result();HeightWorkshop club;WorkshopSession s;ClubProgress original;SavedDesign design;VisualElement root;string folder,locale;float scale;bool hadLocale;
        Keyboard keyboard;Mouse mouse;Touchscreen touch;int pointer;readonly List<InputDevice> paused=new List<InputDevice>();
        InputSettings.BackgroundBehavior background;InputSettings.EditorInputBehaviorInPlayMode editorInput;bool changedInput;
        public void Begin(){Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert||text.Contains("character used for Ellipsis"))result.errors.Add(text);}
        void Check(bool condition,string text){if(!condition)throw new Exception(text);result.checks.Add(text);}
        IEnumerator Frames(int count=8){club.UI.Refresh();for(int i=0;i<count;i++)yield return null;yield return new WaitForEndOfFrame();}
        IEnumerator Wait(Func<bool> ready,string message,float seconds=60){float end=Time.realtimeSinceStartup+seconds;while(!ready()&&Time.realtimeSinceStartup<end)yield return null;Check(ready(),message);yield return Frames();}
        void Capture(string name){var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(folder+"/"+name+".png",image.EncodeToPNG());Destroy(image);}
        IEnumerator Tap(string name)
        {
            var game=UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView"));game.Focus();if(mouse!=null)mouse.MakeCurrent();if(touch!=null)touch.MakeCurrent();yield return Frames();
            var button=root.Q<Button>(name);Check(button!=null&&HeightWorkshopUI.Visible(button)&&button.enabledInHierarchy,"Reachable "+name);button.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(button);yield return Frames();
            var picked=root.panel.Pick(button.worldBound.center);Check(picked==button||button.Contains(picked),"Native hit "+name);var p=club.UI.ElementScreenPoint(button);pointer++;
            bool clicked=false;Action observe=()=>clicked=true;button.clicked+=observe;
            if(touch!=null){InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=UnityEngine.InputSystem.TouchPhase.Began,position=p,pressure=1});yield return null;yield return null;yield return null;InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=UnityEngine.InputSystem.TouchPhase.Ended,position=p});}
            else{InputSystem.QueueStateEvent(mouse,new MouseState{position=p});yield return null;InputSystem.QueueStateEvent(mouse,new MouseState{position=p,buttons=1});yield return null;yield return null;InputSystem.QueueStateEvent(mouse,new MouseState{position=p});}
            yield return Frames();button.clicked-=observe;Check(clicked,"Native click delivered "+name);
        }
        RocketPartDefinition D(string id)=>s.shop.catalog.First(p=>p.id==id);
        string Add(string id,string at="root",int count=1){Check(club.Build.Add(D(id),at,count),"Attach "+id);return club.Build.Nodes.Last().instanceId;}
        void Core(){s.ClearAssembly();s.phase=SessionPhase.Build;club.Back();Check(club.Install(D("B02"),1)&&club.Install(D("P01"),1),"Prepare main bottle and nozzle");club.UI.CancelSelection();}
        void Command(string name)
        {var button=root.Q<Button>(name);var commands=(Dictionary<Button,Action>)typeof(HeightWorkshopUI).GetField("commands",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(club.UI);commands[button]();club.UI.Refresh();}
        void CheckElevatedPET()
        {
            var clip=club.Highlights.Latest;var shells=clip.tracks.Where(t=>t.name=="PET shell").ToArray();Check(shells.Length>0,"Recording retains PET shell mesh tracks");
            foreach(var t in shells){result.renderDiagnostics.Add(t.name+" vertices="+t.mesh.vertexCount+" tangent="+t.mesh.HasVertexAttribute(VertexAttribute.Tangent)+" readable="+t.mesh.isReadable+" scale="+t.poses[0].scale+" dissolve="+t.poses[0].block.GetFloat("_Dissolve"));Check(t.poses[0].visible&&t.poses[0].block.GetFloat("_Dissolve")<.01f,"Recorded PET is visible and not dissolved");}
            Vector3 offset=Vector3.up*193.4f;
            foreach(var frame in clip.frames)frame.focus+=offset;foreach(var track in clip.tracks)foreach(var pose in track.poses)if(pose!=null)pose.position+=offset;
            try
            {
                for(int missing=0;missing<3;missing++)
                {
                    var old=new Dictionary<HeightHighlightCapture.Track,Mesh>();if(missing>0)foreach(var t in shells){old[t]=t.mesh;var fixture=WorkshopPolishedArt.Lathe("PET stream regression",64,44,v=>new Vector2(WorkshopPolishedArt.RadiusAt(v),v-.5f));if(missing==1)fixture.tangents=Array.Empty<Vector4>();else fixture.UploadMeshData(true);t.mesh=fixture;}
                    try
                    {
                        using(var renderer=new HeightHighlightRenderer(clip,s.rig.view,1080,1080))
                        {
                            renderer.Render(.4f);var full=renderer.Read();renderer.EditorSkipPET=true;renderer.Render(.4f);var without=renderer.Read();
                            var a=full.GetPixels32();var b=without.GetPixels32();int changed=0;for(int i=0;i<a.Length;i++)if(Mathf.Abs(a[i].r-b[i].r)+Mathf.Abs(a[i].g-b[i].g)+Mathf.Abs(a[i].b-b[i].b)>6)changed++;
                            File.WriteAllBytes(folder+"/elevated-pet-"+missing+".png",full.EncodeToPNG());File.WriteAllBytes(folder+"/elevated-without-pet-"+missing+".png",without.EncodeToPNG());Destroy(full);Destroy(without);
                            result.renderDiagnostics.Add("PET high-altitude visible pixels, mode 0=imported 1=no-tangent 2=GPU-only: "+missing+": "+changed);Check(changed>150,"PET visibly contributes at 193 m, mesh mode="+missing);
                        }
                    }
                    finally{foreach(var item in old){Destroy(item.Key.mesh);item.Key.mesh=item.Value;}}
                }
            }
            finally{foreach(var frame in clip.frames)frame.focus-=offset;foreach(var track in clip.tracks)foreach(var pose in track.poses)if(pose!=null)pose.position-=offset;}
        }
        IEnumerator AssemblyRegression()
        {
            Core();string joint=Add("J04"),upper=Add("B01",joint+"/upper");Add("P01",upper+"/bottom");Add("F01",upper+"/body",3);string fin=club.Build.Nodes.First(n=>n.parentId==upper&&n.definitionId=="F01").instanceId;string tape=Add("R01",upper+"/body");
            var before=JsonUtility.ToJson(s.CaptureDesign());club.UI.Select(D("F02"));Check(club.UI.SetAttachmentTarget("replace:"+fin),"Occupied upper fin ring offers replacement");Command("install");
            Check(club.Build.Nodes.Count(n=>n.parentId==upper&&n.definitionId=="F02")==3,"Replacement preserves the symmetric fin group");Check(club.Build.Nodes.Any(n=>n.instanceId==tape),"Replacement preserves neighbouring tape");s.UndoDesign();Check(JsonUtility.ToJson(s.CaptureDesign())==before,"Replacement undo restores exact blueprint");
            club.UI.Select(D("R02"));Check(club.UI.SetAttachmentTarget("replace:"+tape),"Occupied upper tape offers replacement");Command("install");Check(club.Build.Nodes.Single(n=>n.instanceId==tape).definitionId=="R02","Tape replaces at its existing position");s.UndoDesign();
            club.UI.SelectInstance(s.parts.First(p=>club.Build.PartId(p)==fin));yield return Frames();Capture("quick-detach");
            if(!club.UI.Touch){InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Delete));yield return null;yield return null;InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return Frames();}
            else yield return Tap("remove-module");
            Check(!club.Build.Nodes.Any(n=>n.parentId==upper&&club.Build.Definition(n).kind==PartKind.Fin),"One action detaches the selected fin group");Check(club.Build.Nodes.Any(n=>n.instanceId==upper),"Quick detach preserves its bottle");s.UndoDesign();Check(JsonUtility.ToJson(s.CaptureDesign())==before,"Quick detach is completely undoable");
            club.UI.CancelSelection();yield return Frames();Check(HeightWorkshopUI.Visible(root.Q("clear")),"Whole-rocket quick detach is discoverable");yield return Tap("clear");Check(club.UI.ModalOpen,"Whole-rocket disassembly asks before clearing");yield return Tap("modal-close");Check(JsonUtility.ToJson(s.CaptureDesign())==before,"Cancel disassembly preserves all parts");
            Core();club.Install(D("N01"),1);before=JsonUtility.ToJson(s.CaptureDesign());club.UI.Select(D("J01"));yield return Frames();Check(root.Q<Label>("attachment-label").text.Contains("头锥")&&JsonUtility.ToJson(s.CaptureDesign())==before,"Incompatible occupied top explains how to detach without silently removing parts");Capture("occupied-top");
            if(!club.UI.Touch)
            {
                club.UI.SelectInstance(s.parts.First(p=>p.attached&&p.definition.kind==PartKind.Nose));var field=new TextField{value="ABC"};root.Q("height-hud").Add(field);field.Focus();yield return Frames();InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Delete));yield return null;yield return null;InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return Frames();Check(s.parts.Any(p=>p.attached&&p.definition.kind==PartKind.Nose),"Delete while editing text never detaches a rocket part");field.RemoveFromHierarchy();club.UI.CancelSelection();
            }
        }
        IEnumerator Run()
        {
            // Real world and recorded material/property-block snapshots; no score or cloud write.
            Core();club.Install(D("F01"),3);string mediaJoint=Add("J04");string mediaUpper=Add("B01",mediaJoint+"/upper");Add("P01",mediaUpper+"/bottom");var report=new FlightReport{flightId="media-fixture",completed=true,landed=true,peak=12.3f,design=s.CaptureDesign(),launchSpec=s.Evaluate(),designLabel=s.DesignLabel};
            club.Highlights.Begin(report);typeof(HeightHighlightCapture).GetMethod("Capture",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(club.Highlights,new object[]{1f});club.Highlights.Latest.sealedClip=true;yield return Frames();Check(club.Highlights.Ready,"Presentation-only clip is ready");
            CheckElevatedPET();
            var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;float renderScale=pipeline.renderScale;pipeline.renderScale=.6f;
            try{using(var renderer=new HeightHighlightRenderer(club.Highlights.Latest,s.rig.view,1920,1080)){renderer.Render(.4f);Check(renderer.Texture.width==1920&&renderer.Texture.height==1080&&!renderer.Texture.useDynamicScale,"Scene export is native 1080p without dynamic resolution");var photo=renderer.Read();File.WriteAllBytes(folder+"/scene-1080p.png",photo.EncodeToPNG());Check(photo.GetPixels32().Where((c,i)=>i%101==0).Select(c=>(int)c.r+(c.g<<8)+(c.b<<16)).Distinct().Count()>100,"PBR scene produces detailed nonempty pixels");Destroy(photo);}Check(Mathf.Abs(pipeline.renderScale-.6f)<.001f,"Export restores mobile render scale");}finally{pipeline.renderScale=renderScale;}
            club.UI.OpenHighlights();yield return Frames();root.Q<TextField>("highlight-name").value=new string('长',28);yield return Tap("highlight-tab-style");if(club.UI.Touch)yield return Tap("highlight-vertical");yield return Frames();
            string photoStatus="denied";int saved=0;HeightHighlightPhotoLibrary.EditorSave=(path,done)=>{Check(File.Exists(path),"Photo save receives a completed local file");saved++;done(new HeightHighlightPhotoLibrary.Result{status=photoStatus});};
            yield return Tap("highlight-save-card");string card=club.UI.HighlightLastFile;Check(File.Exists(card)&&root.Q<Label>("highlight-status").text.Contains("未允许"),"Denied album permission retains PNG and shows an honest result");
            photoStatus="saved";yield return Tap("highlight-save-card");Check(root.Q<Label>("highlight-status").text=="已保存到相册。","Album success is reported only after callback");Capture("album-result");
            HeightHighlightPhotoLibrary.EditorSave=null;yield return Tap("highlight-tab-clip");yield return Tap("highlight-export-video");yield return Wait(()=>!club.UI.HighlightExporting,"Real editor MP4 export finishes",150);result.video=club.UI.HighlightLastFile;
            Check(result.video.EndsWith(".mp4")&&File.Exists(result.video)&&new FileInfo(result.video).Length>30000,"Real 1080p MP4 with game audio is committed");
            string committed=result.video;BackpressureWriter slow=null;HeightHighlightVideo.EditorOpen=(path,w,h)=>slow=new BackpressureWriter(path);yield return Tap("highlight-export-video");yield return Wait(()=>!club.UI.HighlightExporting,"Asynchronous backpressure export finishes",90);
            Check(slow.retries>slow.frames&&slow.complete&&slow.polls>4&&slow.disposed,"Async queue pressure and delayed finish yield without dropping frames");Check(!Directory.GetFiles(folder,"*.partial.*").Any(),"Async success leaves no partial file");
            HeightHighlightVideo.EditorOpen=(path,w,h)=>slow=new BackpressureWriter(path,true);string kept=club.UI.HighlightLastFile;yield return Tap("highlight-export-video");yield return Wait(()=>!club.UI.HighlightExporting,"Encoder error returns to editor",30);Check(club.UI.HighlightLastFile==kept&&File.Exists(kept)&&!Directory.GetFiles(folder,"*.partial.*").Any(),"Encoder error preserves previous file and removes only partial output");
            HeightHighlightVideo.EditorOpen=(path,w,h)=>slow=new BackpressureWriter(path);yield return Tap("highlight-export-video");Check(club.UI.HighlightExporting,"Async export can be cancelled while producing");yield return Tap("modal-close");yield return Wait(()=>!club.UI.HighlightExporting,"Cancel settles asynchronously",30);Check(slow.disposed&&!slow.complete&&!Directory.GetFiles(folder,"*.partial.*").Any(),"Cancel disposes encoder without finalizing or leaking partial output");
            HeightHighlightVideo.EditorOpen=null;club.UI.CloseModal();Check(s.progress.data.settled.Count==0,"Media and assembly checks do not settle or upload synthetic scores");
        }
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(1);club=FindAnyObjectByType<HeightWorkshop>();s=club.session;root=club.UI.Document.rootVisualElement;original=s.progress;design=s.CaptureDesign();scale=Time.timeScale;locale=ClubLocale.Preference;hadLocale=PlayerPrefs.HasKey(ClubLocale.PreferenceKey);ClubLocale.Select("zh-Hans",false);
            folder=Path.GetFullPath("../Design/MediaRepairV30/"+(club.UI.Touch?"Phone":"PC"));Directory.CreateDirectory(folder);club.UI.HighlightExportDirectory=folder;
            s.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"media-repair-"+Guid.NewGuid().ToString("N")+".json"),true);s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();s.progress.data.tutorialSkipped=true;s.progress.data.waterRocketHelpIntroduced=true;Time.timeScale=1;
            background=InputSystem.settings.backgroundBehavior;editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;changedInput=true;
            keyboard=InputSystem.AddDevice<Keyboard>();if(club.UI.Touch)touch=InputSystem.AddDevice<Touchscreen>();else mouse=InputSystem.AddDevice<Mouse>();foreach(var d in InputSystem.devices.ToArray())if(d.enabled&&d!=keyboard&&d!=mouse&&d!=touch){paused.Add(d);InputSystem.DisableDevice(d);}
            var stack=new Stack<IEnumerator>();stack.Push(Run());while(stack.Count>0){bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){result.failure=e.ToString();break;}if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;}
            Restore();Application.logMessageReceived-=Log;result.passed=result.failure==null&&result.errors.Count==0;File.WriteAllText(folder+"/validation.json",JsonUtility.ToJson(result,true));Debug.Log("MEDIA REPAIR passed="+result.passed+" checks="+result.checks.Count+" failure="+result.failure);UnityEditor.EditorApplication.isPlaying=false;
        }
        void Restore()
        {
            HeightHighlightVideo.EditorOpen=null;HeightHighlightPhotoLibrary.EditorSave=null;if(!changedInput)return;changedInput=false;club.UI.CloseModal();s.ClearAssembly();s.RestoreDesign(design);s.progress=original;Time.timeScale=scale;ClubLocale.Select(locale,false);if(hadLocale)PlayerPrefs.SetString(ClubLocale.PreferenceKey,locale);else PlayerPrefs.DeleteKey(ClubLocale.PreferenceKey);PlayerPrefs.Save();
            foreach(var d in new InputDevice[]{keyboard,mouse,touch})if(d!=null&&d.added)InputSystem.RemoveDevice(d);foreach(var d in paused)if(d.added)InputSystem.EnableDevice(d);InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;
        }
        void OnDestroy(){Restore();Application.logMessageReceived-=Log;}
    }
}
#endif
