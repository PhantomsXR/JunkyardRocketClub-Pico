using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
namespace JunkyardRocketClub
{
    // The primary XR loop is embodied: material rack -> real socket -> pour/pump -> launch lever -> trajectory rail.
    // Documents remain optional, spatially parked reading tools for long-form/history/account flows.
    public sealed class XRSpatialWorkbench:MonoBehaviour
    {
        public XRTabletopWorkshop Table {get;private set;}
        public Transform Root {get;private set;}
        public XRSpatialPartToken Held {get;private set;}
        public IReadOnlyList<XRSpatialPartToken> Tokens=>tokens;
        public IReadOnlyCollection<XRAssemblySocket> Sockets=>sockets.Values;
        public XRSpatialControl LaunchHandle {get;private set;}
        public XRSpatialControl Timeline {get;private set;}
        readonly List<XRSpatialPartToken> tokens=new List<XRSpatialPartToken>();
        readonly Dictionary<string,XRAssemblySocket> sockets=new Dictionary<string,XRAssemblySocket>();
        readonly List<Material> materials=new List<Material>();readonly List<Transform> physicalSources=new List<Transform>();
        Transform rack,powerTools,replayTools,confirmTools,selectedTools,timingTools;
        TMP_Text status,materialNote,phaseTitle,pressureText,confirmation;Transform needle;
        XRSpatialControl fill,position,rotation,lateral,delay,separation,quantity;TMP_Text stageReadout;GameObject autoSwitch,nozzleSwitch;PartKind category=PartKind.Bottle;int page;bool ready,armed;
        float next;Material dark,cream,teal,orange;GameObject unlockTool,confirmYes;string catalogKey;
        HeightWorkshop Club=>Table.Session.heightWorkshop;HeightWorkshopUI UI=>Club.UI;WorkshopSession S=>Table.Session;
        Material Mat(Color c){var m=WorkshopArt.Material(c);materials.Add(m);return m;}
        public bool Owns(Transform t)=>Root&&t.IsChildOf(Root)||physicalSources.Any(p=>p&&t.IsChildOf(p));
        public void Setup(XRTabletopWorkshop table)
        {
            Table=table;Root=new GameObject("XR embodied workshop · primary experience").transform;Root.SetParent(transform,false);
            dark=Mat(new Color(.12f,.22f,.25f));cream=Mat(new Color(.91f,.88f,.75f));teal=Mat(new Color(.10f,.55f,.56f));orange=Mat(new Color(.93f,.30f,.12f));
            rack=Anchor("Material carousel",new Vector3(-.53f,1.05f,.14f));
            Shape("Material cradle",PrimitiveType.Cube,rack,new Vector3(0,-.025f,.06f),new Vector3(.38f,.035f,.46f),dark,true);
            materialNote=Text(Root,"拿起一个零件 → 对准亮起的接口 → 松开安装",.018f,new Vector2(.64f,.10f),new Vector3(-.38f,1.42f,.04f));
            // Material categories are physical compartment handles around the rack, not a screen navigation bar.
            var kinds=new[]{PartKind.Bottle,PartKind.Nose,PartKind.Fin,PartKind.Connector,PartKind.Nozzle,PartKind.Tape,PartKind.Weight,PartKind.Utility};
            for(int i=0;i<kinds.Length;i++)
            {
                var kind=kinds[i];var bin=Shape("Compartment · "+kind,PrimitiveType.Cube,Root,new Vector3(-.80f,1.06f,-.10f+i*.105f),new Vector3(.085f,.055f,.075f),dark,true);
                Pressable(bin,()=>ChooseCategory(kind));Text(bin.transform,HeightWorkshopUI.CategoryName(kind),.014f,new Vector2(.12f,.04f),new Vector3(0,.045f,0));
            }
            var pageHandle=Shape("Carousel next shelf handle",PrimitiveType.Capsule,rack,new Vector3(0,.025f,-.21f),new Vector3(.12f,.035f,.035f),teal,true);Pressable(pageHandle,()=>{if(Held)return;page++;catalogKey=null;BuildRack();});
            Text(pageHandle.transform,"换一层材料",.014f,new Vector2(.18f,.04f),new Vector3(0,.04f,0));
            // A mechanical control pod: deliberate pull to progress, physical cover before ignition.
            var launch=Anchor("Launch station",new Vector3(.33f,1.05f,-.20f));Shape("Launch pedestal",PrimitiveType.Cube,launch,Vector3.zero,new Vector3(.22f,.05f,.20f),dark,true);
            LaunchHandle=Control(launch,"发射拉柄",new Vector3(0,.07f,0),0,1,0,(v,commit)=>{if(commit&&v>.8f)PullLaunch();});LaunchHandle.SpringReturn=true;LaunchHandle.Step=.05f;LaunchHandle.Travel=.13f;
            phaseTitle=Text(launch,"",.020f,new Vector2(.38f,.11f),new Vector3(0,.19f,0));
            var cover=Shape("Ignition safety cover",PrimitiveType.Cube,launch,new Vector3(0,.10f,.09f),new Vector3(.18f,.035f,.06f),orange,true);Pressable(cover,()=>{armed=!armed;cover.transform.localRotation=Quaternion.Euler(armed?-65:0,0,0);});Text(cover.transform,"点按安全罩",.014f,new Vector2(.23f,.04f),new Vector3(0,.035f,0));
            var undo=Shape("Undo return wheel",PrimitiveType.Cylinder,Root,new Vector3(-.24f,1.075f,-.22f),new Vector3(.085f,.025f,.085f),teal,true);Pressable(undo,()=>S.UndoDesign());Text(undo.transform,"撤销",.016f,new Vector2(.13f,.04f),new Vector3(0,.045f,0));
            var redo=Shape("Redo return wheel",PrimitiveType.Cylinder,Root,new Vector3(-.12f,1.075f,-.22f),new Vector3(.085f,.025f,.085f),teal,true);Pressable(redo,()=>S.RedoDesign());Text(redo.transform,"重做",.016f,new Vector2(.13f,.04f),new Vector3(0,.045f,0));
            quantity=Control(rack,"对称数量",new Vector3(0,.045f,.37f),1,4,3,(v,_)=>UI.XRSetQuantity(Mathf.RoundToInt(v)));quantity.Step=1;quantity.Travel=.16f;quantity.Readout=Text(rack,"对称数量 · 3",.017f,new Vector2(.30f,.05f),new Vector3(0,.11f,.37f));
            powerTools=Anchor("Power tools",Vector3.zero);
            var tank=Anchor("Graduated fill control",new Vector3(.48f,1.05f,.28f),powerTools);Shape("Fill rail",PrimitiveType.Cube,tank,Vector3.zero,new Vector3(.24f,.012f,.04f),cream);
            fill=Control(tank,"液位",new Vector3(0,.035f,0),0,.85f,.3f,(v,commit)=>{if(Club.CanAddPower){Club.SetFill(v,false);if(commit)S.SaveBlueprint();}});fill.Began=()=>S.BeginDesignEdit();fill.Step=.01f;
            fill.Readout=Text(tank,"",.016f,new Vector2(.28f,.06f),new Vector3(0,.095f,0));
            var gauge=Anchor("Physical pressure gauge",new Vector3(.62f,1.27f,.05f),powerTools);Shape("Gauge case",PrimitiveType.Cylinder,gauge,Vector3.zero,new Vector3(.12f,.018f,.12f),cream).transform.localRotation=Quaternion.Euler(90,0,0);
            needle=Shape("Pressure needle",PrimitiveType.Cube,gauge,new Vector3(0,.025f,-.022f),new Vector3(.006f,.055f,.006f),orange).transform;
            pressureText=Text(gauge,"",.017f,new Vector2(.35f,.13f),new Vector3(0,.11f,0));
            var valve=Shape("Pressure release valve",PrimitiveType.Cylinder,powerTools,new Vector3(.59f,1.08f,-.10f),new Vector3(.08f,.025f,.08f),orange,true);Pressable(valve,()=>Club.ReleasePressure());Text(valve.transform,"泄压阀",.015f,new Vector2(.15f,.05f),new Vector3(0,.055f,0));
            // Existing native XRI pump and pourable prefab assets are reused, not simulated by UI buttons.
            S.pump.transform.position=new Vector3(.58f,.48f,-.04f);physicalSources.Add(S.pump.transform);Table.Reveal(S.pump.transform);
            int liquidIndex=0;foreach(var can in S.GetComponentsInChildren<WorkshopLiquidContainer>(true))
            {can.Relocate(new Vector3(.25f+liquidIndex++*.15f,1.11f,.52f));physicalSources.Add(can.transform);Table.Reveal(can.transform);}
            status=Text(Root,"",.018f,new Vector2(.62f,.15f),new Vector3(0,1.55f,.62f));
            replayTools=Anchor("Tangible replay rail",new Vector3(0,1.14f,.33f));Shape("Time rail",PrimitiveType.Cube,replayTools,Vector3.zero,new Vector3(.52f,.014f,.045f),dark);
            Timeline=Control(replayTools,"时间",new Vector3(0,.035f,0),0,1,0,(v,_)=>Table.Seek(Table.Duration*v));Timeline.Travel=.48f;
            Timeline.Readout=Text(replayTools,"",.017f,new Vector2(.45f,.06f),new Vector3(0,.10f,0));
            var play=Shape("Playback reel",PrimitiveType.Cylinder,replayTools,new Vector3(-.34f,.025f,0),new Vector3(.09f,.025f,.09f),teal,true);Pressable(play,()=>Table.TogglePlayback());Text(play.transform,"播放 / 停",.014f,new Vector2(.16f,.04f),new Vector3(0,.05f,0));
            var inspect=Shape("Inspection magnifier",PrimitiveType.Cylinder,replayTools,new Vector3(.34f,.04f,0),new Vector3(.09f,.015f,.09f),cream,true);Pressable(inspect,()=>Table.ToggleDetail());Text(inspect.transform,"放大结构",.014f,new Vector2(.16f,.04f),new Vector3(0,.05f,0));
            var range=Shape("Height ruler fit collar",PrimitiveType.Cylinder,replayTools,new Vector3(-.52f,.04f,.10f),new Vector3(.09f,.02f,.09f),cream,true);Pressable(range,()=>Table.FitReplay());Text(range.transform,"适配高度尺",.015f,new Vector2(.20f,.05f),new Vector3(0,.05f,0));
            var turn=Control(replayTools,"观察旋转",new Vector3(.50f,.035f,.10f),0,360,0,(v,_)=>Table.SetDetailAngle(v));turn.Step=15;turn.Travel=.14f;turn.Readout=Text(replayTools,"放大结构旋转",.015f,new Vector2(.25f,.05f),new Vector3(.50f,.11f,.10f));
            // A small physical dossier rack is the secondary route to text-heavy production features.
            Dossier("蓝图与记录",new Vector3(-.54f,1.06f,.70f),"collection-open");Dossier("目标与成长",new Vector3(-.39f,1.06f,.76f),"goal-note");Dossier("设置与帮助",new Vector3(-.23f,1.06f,.80f),"settings-open");
            Dossier("俱乐部",new Vector3(-.07f,1.06f,.82f),"ranking-open");Dossier("分享试飞",new Vector3(.10f,1.06f,.80f),"result-highlight");
            unlockTool=Shape("Permanent design licence stamp",PrimitiveType.Cylinder,Root,new Vector3(-.48f,1.12f,-.12f),new Vector3(.08f,.06f,.08f),orange,true);Pressable(unlockTool,()=>UI.ActivateCommand("install"));Text(unlockTool.transform,"购买设计权",.016f,new Vector2(.22f,.05f),new Vector3(0,.08f,0));
            confirmTools=Anchor("Physical confirmation dock",new Vector3(0,1.28f,-.08f));confirmation=Text(confirmTools,"",.018f,new Vector2(.60f,.18f),new Vector3(0,.13f,0));
            var yes=Shape("Confirm grip",PrimitiveType.Cube,confirmTools,new Vector3(.14f,-.035f,0),new Vector3(.10f,.045f,.06f),orange,true);confirmYes=yes;Pressable(yes,()=>UI.ActivateCommand("modal-confirm"));Text(yes.transform,"确认",.016f,new Vector2(.13f,.04f),new Vector3(0,.045f,0));
            var no=Shape("Cancel grip",PrimitiveType.Cube,confirmTools,new Vector3(-.14f,-.035f,0),new Vector3(.10f,.045f,.06f),cream,true);Pressable(no,()=>UI.CloseModal());Text(no.transform,"取消",.016f,new Vector2(.13f,.04f),new Vector3(0,.045f,0));
            selectedTools=Anchor("Part-attached adjustment handles",Vector3.zero);
            position=Control(selectedTools,"轴向位置",new Vector3(-.16f,0,0),-.04f,.04f,0,(v,c)=>{if(c)UI.XRMovePart(v);});position.SpringReturn=true;position.Step=.01f;
            rotation=Control(selectedTools,"径向角度",new Vector3(.16f,0,0),-30,30,0,(v,c)=>{if(c)UI.XRRotatePart(v);});rotation.SpringReturn=true;rotation.Step=5;
            lateral=Control(selectedTools,"横向微调",new Vector3(.16f,0,0),-.04f,.04f,0,(v,c)=>{if(c)UI.XRMovePartLateral(v);});lateral.Step=.01f;lateral.SpringReturn=true;
            var detach=Shape("Detachment collar",PrimitiveType.Cylinder,selectedTools,new Vector3(0,-.09f,0),new Vector3(.09f,.015f,.09f),orange,true);Pressable(detach,()=>UI.QuickDetachSelected());Text(detach.transform,"拆下 · 可撤销",.015f,new Vector2(.24f,.05f),new Vector3(0,-.05f,0));
            nozzleSwitch=Shape("Nozzle operating ring",PrimitiveType.Cylinder,selectedTools,new Vector3(0,.06f,0),new Vector3(.10f,.016f,.10f),teal,true);Pressable(nozzleSwitch,()=>Club.CycleNozzle());Text(nozzleSwitch.transform,"喷嘴工况 · 旋档",.017f,new Vector2(.26f,.05f),new Vector3(0,.06f,0));
            timingTools=Anchor("Part-attached event timers",new Vector3(0,.17f,0),selectedTools);
            delay=Control(timingTools,"启动延时",new Vector3(-.16f,0,0),0,3,.8f,(v,c)=>{if(c)UI.XRSetTiming(delay:v);});delay.Step=.1f;delay.Travel=.18f;
            separation=Control(timingTools,"分离时刻",new Vector3(.16f,0,0),.2f,8,2.4f,(v,c)=>{if(c)UI.XRSetTiming(separation:v);});separation.Step=.1f;separation.Travel=.18f;
            stageReadout=Text(timingTools,"",.018f,new Vector2(.55f,.12f),new Vector3(0,.12f,0));
            autoSwitch=Shape("Automatic separation latch",PrimitiveType.Cube,timingTools,new Vector3(0,-.06f,0),new Vector3(.08f,.035f,.045f),orange,true);Pressable(autoSwitch,()=>{var n=UI.XRSelectedTimingNode;if(n!=null)UI.XRSetTiming(separate:!n.autoSeparate);});Text(autoSwitch.transform,"自动分离开关",.015f,new Vector2(.26f,.05f),new Vector3(0,-.055f,0));
            ready=true;
        }
        Transform Anchor(string name,Vector3 point,Transform parent=null){var t=new GameObject(name).transform;t.SetParent(parent?parent:Root,false);t.localPosition=point;return t;}
        GameObject Shape(string name,PrimitiveType shape,Transform parent,Vector3 at,Vector3 size,Material mat,bool collider=false)=>WorkshopArt.Shape(name,shape,parent,at,size,mat,collider);
        TMP_Text Text(Transform parent,string value,float size,Vector2 area,Vector3 at){var t=XRTabletopWorkshop.Text(Root,value,size,area,new Color(.08f,.18f,.21f));
            t.transform.position=parent.position+parent.rotation*at;var label=t.gameObject.AddComponent<XRSpatialLabel>();label.anchor=parent;label.offset=at;t.textWrappingMode=TextWrappingModes.Normal;return t;}
        XRSpatialControl Control(Transform parent,string name,Vector3 at,float low,float high,float value,Action<float,bool> action)
        {var go=Shape(name,PrimitiveType.Capsule,parent,at,new Vector3(.055f,.045f,.055f),teal,true);var c=go.AddComponent<XRSpatialControl>();c.Setup(name,low,high,value,action);return c;}
        void Pressable(GameObject go,Action action)
        {
            var press=go.AddComponent<XRSimpleInteractable>();press.selectEntered.AddListener(e=>{S.feedback.Play("tap",go.transform.position,WorkshopPart.Hand(e.interactorObject.transform));action();});
            var original=go.transform.localScale;press.hoverEntered.AddListener(_=>go.transform.localScale=original*1.08f);press.hoverExited.AddListener(_=>go.transform.localScale=original);
        }
        void Dossier(string name,Vector3 at,string command)
        {var book=Shape("Dossier · "+name,PrimitiveType.Cube,Root,at,new Vector3(.10f,.13f,.035f),teal,true);Pressable(book,()=>Table.OpenWorkspace(command));Text(book.transform,name,.014f,new Vector2(.18f,.05f),new Vector3(0,.09f,0));}
        public void ChooseCategory(PartKind kind){if(Held||!Club.CanAssemble)return;category=kind;page=0;catalogKey=null;UI.CancelSelection();BuildRack();}
        void BuildRack()
        {
            if(S.progress==null||Held)return;var entries=S.shop.catalog.Where(p=>p.kind==category).OrderBy(p=>p.id).ToArray();int pages=Mathf.Max(1,Mathf.CeilToInt(entries.Length/4f));page%=pages;
            string key=category+"|"+page;if(catalogKey==key)return;catalogKey=key;
            foreach(var token in tokens)if(token)Destroy(token.gameObject);tokens.Clear();
            for(int i=0;i<4&&page*4+i<entries.Length;i++)
            {var part=entries[page*4+i];var go=new GameObject("Material sample · "+part.id);go.transform.SetParent(rack,false);var token=go.AddComponent<XRSpatialPartToken>();token.Setup(this,part,rack.TransformPoint(new Vector3((i%2-.5f)*.20f,.018f,(i/2)*.22f)));tokens.Add(token);}
            materialNote.text=HeightWorkshopUI.CategoryName(category)+" · "+(page+1)+" / "+pages+"\n拿起样品，放进亮起的接口。";
        }
        public void Describe(XRSpatialPartToken token)
        {materialNote.text=token.Definition.title+" · "+(S.progress.Owns(token.Definition)?"永久可用":S.progress.HasPartAccess(token.Definition)?S.progress.UnlockPrice(token.Definition)+" 币解锁":S.progress.PartAccessText(token.Definition))+"\n"+token.Definition.description;}
        public void PickMaterial(XRSpatialPartToken token){if(!Club.CanAssemble)return;Held=token;UI.SelectFromPalette(token.Definition);Describe(token);}
        public void ReleaseMaterial(XRSpatialPartToken token){if(Held==token)Held=null;if(!UI.ModalOpen&&S.progress.Owns(token.Definition))UI.CancelSelection();}
        public bool CanPlace(XRSpatialPartToken token,string key)
        {
            if(!ready||!token||token.Bench!=this||token!=Held||!Club.CanAssemble)return false;
            var targets=UI.XRTargets().OrderBy(t=>Vector3.SqrMagnitude(t.position-token.transform.position)).ThenBy(t=>t.key,StringComparer.Ordinal).ToList();
            return targets.Count>0&&targets[0].key==key;
        }
        public void PreviewSocket(string key)=>UI.SetAttachmentTarget(key);
        public void CommitSocket(XRAssemblySocket socket,XRSpatialPartToken token)
        {if(!CanPlace(token,socket.Key))return;bool installed=UI.ActivateXRTarget(socket.Key);token.Complete();socket.interactionManager.SelectExit((IXRSelectInteractor)socket,(IXRSelectInteractable)token.Grab);Held=null;if(installed)S.feedback.Play("snap",socket.transform.position);else S.Notify(S.Notice??"当前放置未通过校验，作品保持原样");}
        public void PullLaunch()
        {
            if(Held&&Held.Grab.isSelected){S.Notify("先放下手中的零件，再继续试飞");return;}
            if(S.phase==SessionPhase.Countdown){Table.Primary();return;}
            if(Club.Step==HeightStep.Launch&&!armed){S.Notify("先掀开安全罩，再拉动发射柄");return;}
            if(!Club.PrimaryAvailable)return;Table.Primary();armed=false;
        }
        void SyncSockets()
        {
            var valid=UI.XRTargets().ToList();foreach(var key in sockets.Keys.Where(k=>!valid.Any(v=>v.key==k)).ToArray()){Destroy(sockets[key].gameObject);sockets.Remove(key);}
            foreach(var target in valid)
            {
                if(!sockets.TryGetValue(target.key,out var socket))
                {
                    var go=new GameObject("Native assembly socket · "+target.key);go.SetActive(false);go.transform.SetParent(Root,false);var trigger=go.AddComponent<SphereCollider>();trigger.isTrigger=true;trigger.radius=.075f;
                    socket=go.AddComponent<XRAssemblySocket>();socket.Setup(this,target.key);
                    var bead=Shape("Compatible interface",PrimitiveType.Sphere,go.transform,Vector3.zero,Vector3.one*.032f,teal);Text(go.transform,target.label,.014f,new Vector2(.22f,.055f),new Vector3(0,.05f,0));
                    sockets.Add(target.key,socket);go.SetActive(true);
                }
                socket.transform.position=target.position;
            }
        }
        void Update()
        {
            if(!ready||S.progress==null)return;bool solo=!Club.Friends.Active;Root.gameObject.SetActive(solo);if(!solo)return;
            foreach(var t in physicalSources)if(t){bool pump=t.GetComponent<WorkshopPump>();foreach(var r in t.GetComponentsInChildren<Renderer>())r.forceRenderingOff=!Club.CanAddPower;}
            if(Time.unscaledTime<next)return;next=Time.unscaledTime+.10f;BuildRack();SyncSockets();
            rack.gameObject.SetActive(Club.CanAssemble);powerTools.gameObject.SetActive(Club.CanAddPower);replayTools.gameObject.SetActive(Table.Reviewing);
            unlockTool.SetActive(Club.CanAssemble&&UI.Selected&&!S.progress.Owns(UI.Selected));
            quantity.gameObject.SetActive(category==PartKind.Fin||category==PartKind.Weight);quantity.Readout.gameObject.SetActive(quantity.gameObject.activeSelf);
            phaseTitle.text=Club.PrimaryText+"\n"+(S.phase==SessionPhase.Countdown?"拉柄可取消倒数":Club.Step==HeightStep.Launch?(armed?"已解锁 · 拉动点火":"掀安全罩 → 拉动点火"):"抓住拉柄向右拉到底");
            status.text=S.phase==SessionPhase.Flying?S.LiveHeight.ToString("F1")+" m\n最高 "+S.LivePeak.ToString("F1")+" m":Table.Reviewing?(S.LastReport?.peak.ToString("F1")??"0")+" m · 拉动时间滑块复盘":Club.Hint+(string.IsNullOrEmpty(S.Notice)?"":"\n"+S.Notice);
            pressureText.text=Club.PreparedPressure.ToString("F0")+" / "+Club.PressureLimit.ToString("F0")+"\n"+Club.PressureRisk;needle.localRotation=Quaternion.Euler(0,0,110-220*Mathf.Clamp01(Club.PreparedPressure/Mathf.Max(1,Club.PressureLimit)));
            fill.Display(S.fill,"液体 "+(S.fill*100).ToString("F0")+"% · 可倾倒，也可移动液位柄");Timeline.Display(Table.Duration>0?Table.ReviewTime/Table.Duration:0,Table.ReviewTime.ToString("F1")+" / "+Table.Duration.ToString("F1")+" 秒");
            bool confirming=UI.XRDialogOpen&&!Table.ToolsOpen;confirmYes.SetActive(UI.XRHasConfirmation);confirmTools.gameObject.SetActive(confirming);if(confirming)confirmation.text=UI.XRConfirmationText;
            Vector3 point=default;bool editing=Club.CanAssemble&&UI.XRSelectedWorld(out point);selectedTools.gameObject.SetActive(editing);if(editing)selectedTools.position=point+Vector3.up*.08f;
            bool movable=editing&&UI.Selected&&(UI.Selected.kind==PartKind.Fin||UI.Selected.kind==PartKind.Weight);position.gameObject.SetActive(movable);rotation.gameObject.SetActive(movable&&UI.XRCanRotateSelected);lateral.gameObject.SetActive(movable&&UI.XRGraphSelected);
            nozzleSwitch.SetActive(editing&&UI.Selected&&UI.Selected.id=="P04");
            var timing=UI.XRSelectedTimingNode;timingTools.gameObject.SetActive(editing&&timing!=null);
            if(timing!=null){bool valve=UI.Selected.ability==ModuleAbility.DelayValve;delay.Display(timing.delay,"");separation.Display(timing.separation,"");separation.gameObject.SetActive(!valve);autoSwitch.SetActive(!valve);stageReadout.text="启动 "+timing.delay.ToString("F1")+" s"+(valve?" · 保持连接":" · 分离 "+timing.separation.ToString("F1")+" s\n自动分离 "+(timing.autoSeparate?"开":"关"));}
            foreach(var t in Root.GetComponentsInChildren<TMP_Text>())t.transform.rotation=S.rig.view.transform.rotation;
            Table.Console.Document.gameObject.SetActive(false);
        }
        void OnDestroy(){foreach(var m in materials)if(m)Destroy(m);if(Root)Destroy(Root.gameObject);}
    }
}
