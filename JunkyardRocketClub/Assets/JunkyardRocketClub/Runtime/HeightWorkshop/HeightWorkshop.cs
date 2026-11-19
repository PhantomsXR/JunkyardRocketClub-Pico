using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR;
namespace JunkyardRocketClub
{
    public enum HeightStep { Assembly, Power, Launch }
    // The cloned scene owns its economy, preparation and UI; the original scene keeps its campaign.
    public sealed partial class HeightWorkshop:MonoBehaviour
    {
        public static readonly WorkshopMission HeightMission=new WorkshopMission("height-club","冲高挑战",MissionKind.Budget,.5f,budget:int.MaxValue);
        public WorkshopSession session;public WorkshopFlow flow;public HeightWorkshopUI UI {get;private set;}
        public XRWorkshopUI XRUI {get;internal set;}
        internal void AttachSharedWindowUI(HeightWorkshopUI presentation){UI=presentation;}
        public HeightStep Step {get;private set;}
        public float PreparedPressure {get;private set;}
        // Kept only for loading old prototypes; these propulsion modes are retired.
        public bool MentosAdded=>false;
        public bool ChemicalLoaded=>false;
        public bool FuseAttached=>false;
        public bool ChemicalMode=>false;
        public bool CanAssemble=>Step==HeightStep.Assembly&&session.CanEdit&&(!session.progress.SupportActive||changingSupport);
        public bool CanAddPower=>Step==HeightStep.Power&&session.CanEdit;
        public JunkyardRocketClub.Multiplayer.HeightFriendMatch Friends {get;private set;}
        public ClubProgress PermanentProgress=>Friends&&Friends.Active?Friends.PermanentProgress:Rankings&&Rankings.Participating?Rankings.PermanentProgress:session.progress;
        public HeightTutorial Tutorial {get;private set;}
        public HeightBlueprintLibrary Library {get;private set;}
        public HeightBuildGraph Build {get;private set;}
        public HeightHighlightCapture Highlights {get;private set;}
        public HeightOnlineRankingSession Rankings {get;private set;}
        public bool AssemblyReady=>session.bottle&&session.HasCustomNozzle&&Build.Preflight(out _);
        public bool CanMount=>CanAddPower&&AssemblyReady&&PowerReady&&Mass<=HeightCareerRules.Active.maximumMass&&(!Rankings||!Rankings.Participating||session.BuildCost<=Rankings.Challenge.budget);
        public bool PowerReady=>session.fill>.01f&&PreparedPressure>=12;
        public int Level=>1;
        public float Mass {get{var s=session.Evaluate();return s.dryMass+s.capacityLitres*session.fill*s.liquidDensity+RocketGasReservoir.StoredGasMass(s.capacityLitres,session.fill,PreparedPressure,session.gasId);}}
        public static float PadMass(int level)=>HeightCareerRules.Active.maximumMass;
        public static float PadHeight(int level)=>float.PositiveInfinity;
        public static float PadPressure(int level)=>HeightCareerRules.Active.maximumPressure;
        public int UpgradePrice=>0;
        public float PressureLimit=>Mathf.Min(HeightCareerRules.Active.maximumPressure,session.Evaluate().strength*1.3f,Rankings&&Rankings.Participating?Rankings.Challenge.maximumPressure:float.PositiveInfinity);
        public float WeakestBottle=>Mathf.Min(session.Evaluate().strength,Build.Nodes.Where(n=>Build.Definition(n).kind==PartKind.Bottle).Select(n=>Build.BottleStrength(n)).DefaultIfEmpty(float.MaxValue).Min());
        public string PressureRisk=>PreparedPressure>WeakestBottle*1.23f?"危险 · 已超过结构极限":PreparedPressure>WeakestBottle?"边缘 · 可能发生结构失效":"安全 · 结构耐受范围内";
        public string StageTitle=>Step==HeightStep.Assembly?"选择组件，组装火箭":Step==HeightStep.Power?"添加动力":"点火发射";
        public string Hint=>session.IsTransferring?"火箭正在移动，请稍候":session.phase==SessionPhase.Result?"查看材料回收，再调整蓝图。损坏与丢失的材料需补购。":
            session.phase==SessionPhase.Countdown?"倒计时已锁定设计 · 可取消发射":session.phase==SessionPhase.Flying?"只读观赛 · 发射后无法操控火箭":
            Step==HeightStep.Assembly?(!session.bottle?"先装饮料瓶，再装一个喷嘴；尾翼可以对称复制":!session.HasCustomNozzle?"请安装有效喷嘴，再进入动力准备":"调整尾翼、配重或头锥，然后准备动力"):
            Step==HeightStep.Power?"调节水量并打气，观察质量与结构风险":"火箭已就位 · 发射后只看设计飞得多高";
        public string PrimaryText=>session.phase==SessionPhase.Result?"改装这枚火箭":session.phase==SessionPhase.Countdown?"取消倒计时":session.phase==SessionPhase.Flying?"飞行中":
            session.IsTransferring?"移动中…":Step==HeightStep.Assembly?"组装完成  →":Step==HeightStep.Power?"送上发射台  →":"点火发射！";
        public bool PrimaryAvailable=>(session.phase!=SessionPhase.Result||!FlightCamera||FlightCamera.ResultsReady)&&session.progress!=null&&!session.IsTransferring&&!session.parts.Any(p=>p.IsHeld)&&!(session.Tabletop&&session.Tabletop.Spatial&&session.Tabletop.Spatial.PreparationHeld)&&
            (session.phase==SessionPhase.Result||session.phase==SessionPhase.Countdown||Step==HeightStep.Assembly&&AssemblyReady||Step==HeightStep.Power&&CanMount||Step==HeightStep.Launch&&(session.phase==SessionPhase.Mounted||session.phase==SessionPhase.Pumping));
        public HeightFlightCamera FlightCamera {get;private set;}
        internal void SetupIsolatedMatch(WorkshopSession owner)
        {session=owner;enabled=false;Build=gameObject.AddComponent<HeightBuildGraph>();Build.Setup(this);}
#if UNITY_EDITOR || UNITY_SERVER
        internal void SetupVerification(WorkshopSession owner)
        {session=owner;enabled=false;Build=gameObject.AddComponent<HeightBuildGraph>();Build.Setup(this);}
#endif
        bool preparing;Label crtNumbers;RocketSchematic crtSchematic;
        public void Setup(WorkshopFlow owner,bool dedicatedXR=false)
        {
            XRAvatarSelection.Wallet=()=>this&&session?PermanentProgress:null;
            flow=owner;flow.flightPresentation.enabled=false;
            if(session.rig.desktop||session.rig.touch)flow.primary.gameObject.SetActive(false);
            flow.undoButton.gameObject.SetActive(false);flow.resetButton.gameObject.SetActive(false);flow.trayRing.gameObject.SetActive(false);
            var crt=flow.dashboard.GetComponent<WorkshopCRT>();crt.powerKey.gameObject.SetActive(false);crt.manualKey.gameObject.SetActive(false);
            session.shop.categoryButton.gameObject.SetActive(false);session.shop.pageButton.gameObject.SetActive(false);
            // The rack stays as scenery and XR stock. The left 2D panel owns browsing.
            session.shop.enabled=false;session.shop.inspector.gameObject.SetActive(false);
            Build=gameObject.AddComponent<HeightBuildGraph>();Build.Setup(this);
            Library=gameObject.AddComponent<HeightBlueprintLibrary>();Library.Setup(this);
            FlightCamera=gameObject.AddComponent<HeightFlightCamera>();FlightCamera.Setup(session);
            Highlights=gameObject.AddComponent<HeightHighlightCapture>();Highlights.Setup(session);
            if(!dedicatedXR){UI=gameObject.AddComponent<HeightWorkshopUI>();UI.Setup(this);}
            Rankings=gameObject.AddComponent<HeightOnlineRankingSession>();Rankings.Setup(this);
            Friends=gameObject.AddComponent<JunkyardRocketClub.Multiplayer.HeightFriendMatch>();Friends.Setup(this);
            gameObject.AddComponent<ClubSceneAppearance>().Setup(this);
            if(UI){Tutorial=gameObject.AddComponent<HeightTutorial>();Tutorial.Setup(this,UI.Document.rootVisualElement);}
            var input=gameObject.AddComponent<HeightWorkshopInput>();if(UI)input.Setup(this);else input.enabled=false;

            foreach(var checklist in GetComponentsInChildren<WorkshopChecklist>(true))checklist.gameObject.SetActive(false);
            if(session.liquidInfoText)session.liquidInfoText.gameObject.SetActive(false);
            foreach(var item in GetComponentsInChildren<Transform>(true))if(item.name=="Liquid info enamel")item.gameObject.SetActive(false);
            foreach(var label in GetComponentsInChildren<TMPro.TMP_Text>(true))
            {
                var sourceText=ClubLocaleView.SourceText(label);ClubLocaleView.Set(label,sourceText?.Replace("旧物火箭俱乐部","破烂火箭社").Replace("旧物火箭\n俱乐部","破烂\n火箭社"));
                if(!string.IsNullOrEmpty(sourceText)&&(sourceText=="我的设计"||sourceText.Contains("GOOD\nIDEAS")||sourceText.Contains("实验\n探索")||sourceText.Contains("动手 · 探索")||sourceText.Contains("小小的创意")||sourceText.Contains("Small Rockets")))label.gameObject.SetActive(false);
            }
        }
        public void Advance(XRNode? hand=null)
        {
            if(Friends&&Friends.Active)return;
            if(!PrimaryAvailable)return;
            if(session.phase==SessionPhase.Result){session.Retry(hand);return;}
            if(session.phase==SessionPhase.Countdown){session.Vent(hand);return;}
            if(Step==HeightStep.Assembly)
            {Step=HeightStep.Power;session.SaveBlueprint();session.Notify("第 2 步 · 调整水量并打气");}
            else if(Step==HeightStep.Power)
            {if(!preparing)ReviewMaterialLaunch(()=>{if(session.Tabletop&&session.Tabletop.FreeRoom&&session.Tabletop.FreeRoom.Active)session.Tabletop.FreeRoom.BeginPlacement();else StartCoroutine(LoadPad(hand));});}
            else session.Launch(hand);
            UI?.Refresh();
        }
        public void LaunchFreeRoom(){if(session.Tabletop&&session.Tabletop.FreeRoom&&session.Tabletop.FreeRoom.Active&&!preparing&&CanMount)StartCoroutine(LoadPad(null));}
        IEnumerator LoadPad(XRNode? hand)
        {
            preparing=true;session.Mount(hand);
            if(session.phase!=SessionPhase.Mounted){preparing=false;yield break;}
            FlightCamera.Begin();
            while(session.IsTransferring)yield return null;
            if(session.phase!=SessionPhase.Mounted){preparing=false;yield break;}
            session.pressure=PreparedPressure;
            if(Rankings&&Rankings.Participating)
            {
                session.Notify("正在锁定挑战设计…");
                var pending=Rankings.LockAsync(session.CurrentReport);
                while(!pending.IsCompleted)yield return null;
                if(pending.IsFaulted||pending.IsCanceled){session.Vent();preparing=false;session.Notify("挑战设计未锁定，请检查预算、材料和网络后重试");yield break;}
                if(session.phase!=SessionPhase.Mounted){preparing=false;yield break;}
            }
            Step=HeightStep.Launch;preparing=false;
            if(session.Tabletop){session.Notify("火箭已就位 · 倒计时发射");session.Launch(hand);}
            else session.Notify("第 3 步 · 点火发射");
            UI?.Refresh();
        }
        public void Back()
        {
            if(session.IsTransferring||session.phase==SessionPhase.Flying||session.phase==SessionPhase.Result)return;
            if(Step==HeightStep.Launch){session.Vent();return;}
            Step=HeightStep.Assembly;ResetAirCharge();session.SaveBlueprint();UI?.Refresh();
        }
        public void RestorePreparation(float value)
        {PreparedPressure=float.IsFinite(value)?Mathf.Clamp(value,0,PressureLimit):0;}
        public void ResetAirCharge(){PreparedPressure=0;}
        void RestoreView(){if(FlightCamera)FlightCamera.ReturnToBench();}
        public void OnVented(){Step=HeightStep.Power;ResetAirCharge();session.SaveBlueprint();RestoreView();}
        public void OnRetry()
        {
            Step=HeightStep.Assembly;
            if(session.LastReport?.design!=null){session.fill=session.LastReport.design.fill;RestorePreparation(session.LastReport.design.preparedPressure);}
            Build.ResetFlight();session.ApplyMaterialReturnsAtBench();session.SaveBlueprint();RestoreView();
            if(session.progress.SupportActive)
            {
                if(session.progress.data.coins>=session.progress.SupportTarget){EndSupportTask();return;}
                Step=HeightStep.Power;session.fill=.3f;PreparedPressure=48;
            }
        }
        public bool SetFill(float value,bool persist=true)
        {
            if(!CanAddPower||!float.IsFinite(value))return false;
            if(session.progress.SupportActive&&Mathf.Abs(value-.3f)>.001f)return false;
            if(persist)session.BeginDesignEdit();session.fill=Mathf.Clamp(value,0,.85f);ResetAirCharge();if(persist)session.SaveBlueprint();return true;
        }
        public bool FillSoda()
        {
            if(!CanAddPower)return false;
            var water=WorkshopAssets.Active.liquids.FirstOrDefault(d=>d.id=="water")??WorkshopAssets.Active.liquids[0];
            session.SelectLiquid(session.liquid?session.liquid:water);SetFill(.3f);
            session.feedback.Play("pour",session.buildPosition);session.Notify("装液 30% · 接着打气，或调整液量作对比");return true;
        }
        public bool Pump(XRNode? hand=null)
        {
            if(!CanAddPower)return false;
            if(session.progress.SupportActive){session.fill=.3f;PreparedPressure=48;session.SaveBlueprint();return true;}
            if(session.fill<=.01f){session.Notify("请先加水");return false;}
            float next=Mathf.Min(PressureLimit,PreparedPressure+HeightCareerRules.Active.pressureStep);
            if(next<=PreparedPressure+.001f){session.Notify("已达到供气上限");return false;}
            PreparedPressure=next;session.SaveBlueprint();session.pump?.Pulse();session.feedback.Play("pump",session.buildPosition,hand);
            if(PreparedPressure>session.Evaluate().strength)session.Notify(PressureRisk);return true;
        }
        public bool SetPressure(float value,bool persist=true)
        {
            if(!CanAddPower||session.fill<=.01f||!float.IsFinite(value))return false;
            if(session.progress.SupportActive&&Mathf.Abs(value-48)>.05f)return false;
            PreparedPressure=Mathf.Clamp(Mathf.Round(value),0,PressureLimit);if(persist)session.SaveBlueprint();return true;
        }
        public bool ReleasePressure()
        {if(!CanAddPower)return false;ResetAirCharge();session.SaveBlueprint();return true;}
        public bool AddMentos()=>false;
        public bool UnlockChemical()=>false;
        public bool ChooseChemical(bool value)=>!value;
        public bool LoadChemical()=>false;
        public bool AttachFuse()=>false;
        public bool UpgradePad()=>false;
        public bool RetrySame()
        {
            if(session.phase!=SessionPhase.Result||!PrimaryAvailable)return false;
            bool support=session.progress.SupportActive;session.Retry();if(!support||session.progress.SupportActive)Step=HeightStep.Power;return true;
        }
        public void SaveDesign()
        {
            if(session.phase==SessionPhase.Result&&session.LastReport?.design!=null)
            {session.progress.data.designs[session.progress.data.selectedDesign]=session.LastReport.design.Copy();session.progress.Save();session.Notify("本次发射蓝图已保存");}
            else session.StoreDesign();
        }
        public void DuplicateDesign()
        {
            if(!CanAssemble||!session.bottle)return;
            var copy=session.CaptureDesign();copy.name="改装副本";
            session.progress.data.selectedDesign=1-session.progress.data.selectedDesign;
            session.progress.data.designs[session.progress.data.selectedDesign]=copy;session.progress.Save();session.Notify("已复制到另一蓝图槽，原方案仍保留");
        }
        public void RotateCore(PartKind kind,float amount,WorkshopPart groupMember=null)
        {
            if(!CanAssemble)return;var parts=session.parts.Where(p=>p.attached&&!Build.OwnsPart(p)&&p.definition.kind==kind&&
                (kind!=PartKind.Fin||!groupMember||p.SameFinGroup(groupMember))).ToArray();if(parts.Length==0)return;
            session.BeginDesignEdit();
            foreach(var p in parts)
            {
                if(kind==PartKind.Weight)p.assemblyPosition=Quaternion.Euler(0,amount*6,0)*p.assemblyPosition;
                else if(kind==PartKind.Fin){var e=p.assemblyRotation.eulerAngles;e.z=Mathf.Clamp(Mathf.DeltaAngle(0,e.z)+amount,-15,15);p.assemblyRotation=Quaternion.Euler(e);}
                p.SyncAssemblyPose();
            }
            session.SaveBlueprint();
        }
        public bool CycleNozzle()
        {if(!CanAssemble)return false;session.BeginDesignEdit();session.nozzleMode=(session.nozzleMode+1)%3;session.SaveBlueprint();return true;}
        public bool RemoveCore(PartKind kind)
        {
            if(!CanAssemble||kind==PartKind.Bottle)return false;
            if(kind==PartKind.Tape&&session.reinforced)
            {session.BeginDesignEdit();var seam=session.bottle.transform.Find("Reinforced seam");if(seam)Destroy(seam.gameObject);session.reinforced=false;session.tape=null;session.SaveBlueprint();return true;}
            var parts=session.parts.Where(p=>p.attached&&!Build.OwnsPart(p)&&p.definition.kind==kind).ToArray();
            if(parts.Length==0)return false;session.BeginHeightAssemblyBatch();try{foreach(var p in parts)session.Detach(p,true);}finally{session.EndHeightAssemblyBatch();}return true;
        }
        public void MoveCore(PartKind kind,float amount)
        {
            if(!CanAssemble||!session.bottle)return;
            var parts=session.parts.Where(p=>p.attached&&!Build.OwnsPart(p)&&p.definition.kind==kind).ToArray();if(parts.Length==0)return;
            session.BeginDesignEdit();if(kind==PartKind.Fin)ArrangeFins(parts[0].assemblyPosition.y+amount);
            else if(kind==PartKind.Weight)foreach(var p in parts){var pos=p.assemblyPosition;pos.y=Mathf.Clamp(pos.y+amount,-session.bottle.definition.height*.4f,session.bottle.definition.height*.26f);p.assemblyPosition=pos;p.SyncAssemblyPose();}
            session.SaveBlueprint();
        }
        internal void MoveCoreFinGroup(WorkshopPart member,float amount)
        {
            if(!CanAssemble||!session.bottle)return;
            var fins=session.parts.Where(p=>p.attached&&!Build.OwnsPart(p)&&p.definition.kind==PartKind.Fin&&p.SameFinGroup(member)).ToArray();
            if(fins.Length==0)return;
            var range=FinHeightRange(session.bottle.definition.height);
            float shift=Mathf.Clamp(amount,range.min-fins.Min(p=>p.assemblyPosition.y),range.max-fins.Max(p=>p.assemblyPosition.y));
            if(shift==0)return;
            session.BeginDesignEdit();
            foreach(var fin in fins)
            {
                fin.assemblyPosition+=Vector3.up*shift;
                fin.SyncAssemblyPose();
            }
            Build.RefreshFinExtension("root");
            session.SaveBlueprint();
        }
        public bool Install(RocketPartDefinition definition,int count)
        {
            if(!CanAssemble||(Rankings&& !Rankings.Allows(definition))||(Friends&&!Friends.Allows(definition)))return false;
            if(definition.kind==PartKind.Connector||definition.kind==PartKind.Utility)return Build.Add(definition,"root");
            if(Friends&&!Friends.CanInstallCore(definition,count))return false;
            if(!session.progress.Owns(definition)){session.Notify("先购买材料或通过研究获得基础材料，再安装");return false;}
            if(definition.kind==PartKind.Nose&&Build.Nodes.Any(n=>n.parentId=="root"&&n.socket=="top")){session.Notify("顶部已有连接结构，请把头锥安装到上层瓶体");return false;}
            if(definition.kind!=PartKind.Bottle&&!session.bottle){session.Notify("先安装饮料瓶");return false;}
            var old=session.parts.Where(p=>p.attached&&!Build.OwnsPart(p)&&p.definition.kind==definition.kind).ToArray();
            if(definition.kind==PartKind.Fin||definition.kind==PartKind.Weight)
            {
                session.BeginHeightAssemblyBatch();
                try
                {
                    foreach(var p in old)session.Detach(p,true);
                    for(int i=0;i<Mathf.Clamp(count,1,4);i++)if(!session.shop.InstallDefinition(definition))return false;
                    if(definition.kind==PartKind.Fin)ArrangeFins();
                }
                finally{session.EndHeightAssemblyBatch();}
            }
            else if(definition.kind==PartKind.Tape&&session.reinforced)
            {
                if(session.tape==definition)return true;
                session.BeginHeightAssemblyBatch();
                try{var seam=session.bottle.transform.Find("Reinforced seam");if(seam)Destroy(seam.gameObject);session.reinforced=false;session.tape=null;if(!session.shop.InstallDefinition(definition))return false;}
                finally{session.EndHeightAssemblyBatch();}
            }
            else if(old.Length>0){if(!session.ReplaceAssemblyPart(old[0],definition))return false;}
            else if(!session.shop.InstallDefinition(definition))return false;
            RestorePreparation(PreparedPressure);session.SaveBlueprint();session.Notify("已安装 "+ClubText.Part(definition)+(definition.kind==PartKind.Fin?" · 尾翼自动吸附，可上下拖动":""));return true;
        }
        internal static (float min,float max) FinHeightRange(float bottleHeight)=>(-bottleHeight*.4f,bottleHeight*.26f);
        public void ArrangeFins(float? height=null)
        {
            var fins=session.parts.Where(p=>p.attached&&!Build.OwnsPart(p)&&p.definition.kind==PartKind.Fin).ToArray();if(!session.bottle)return;
            float bottleHeight=session.bottle.definition.height;var range=FinHeightRange(bottleHeight);
            float y=Mathf.Clamp(height??-bottleHeight*.25f,range.min,range.max);
            for(int i=0;i<fins.Length;i++){var pose=session.DesktopMountPose(fins[i].definition,i,fins.Length);pose.position.y=y;fins[i].assemblyPosition=pose.position;fins[i].assemblyRotation=pose.rotation*Quaternion.Euler(0,0,Mathf.DeltaAngle(0,fins[i].assemblyRotation.eulerAngles.z));if(!fins[i].IsHeld)fins[i].SyncAssemblyPose();}
        }
        public void SelectPart(WorkshopPart part){if(XRUI)XRUI.Controller.SelectInstance(part);else UI?.SelectInstance(part);}
        public void RefreshFlow()
        {
            if(session.progress==null)return;
            flow.primary.SetAvailable(PrimaryAvailable);ClubLocaleView.Set(flow.primary.label,PrimaryText);flow.primary.attention=PrimaryAvailable;
            ClubLocaleView.Set(flow.trayLabel,StageTitle);flow.trayLabel.gameObject.SetActive(false);
            flow.gauge.SetActive(Step!=HeightStep.Assembly);flow.instruction=Hint;
            foreach(var p in session.parts){p.Guide(CanAssemble&&!session.bottle&&p.definition.kind==PartKind.Bottle);p.Lock(!CanAssemble);}
            if(UI&&!UI.SharedWindowsOnly)flow.dashboard.Refresh(session.Evaluate());
            if(session.pressureText)ClubLocaleView.Set(session.pressureText,(session.phase==SessionPhase.Build?PreparedPressure:session.TelemetryPressure).ToString("F0")+" 格");
        }
        public void RefreshCRT(UIDocument document)
        {
            if(session.progress==null)return;
            if(crtNumbers==null)
            {
                var root=document.rootVisualElement;root.Clear();root.style.flexDirection=FlexDirection.Column;root.style.paddingLeft=28;root.style.paddingRight=28;root.style.paddingTop=23;root.style.paddingBottom=20;root.style.color=new Color(.79f,.94f,.86f);
                var heading=new Label("当前火箭");heading.style.fontSize=29;root.Add(heading);
                var row=new VisualElement();row.style.flexDirection=FlexDirection.Row;row.style.flexGrow=1;root.Add(row);
                crtSchematic=new RocketSchematic();crtSchematic.style.width=175;row.Add(crtSchematic);
                crtNumbers=new Label();crtNumbers.style.fontSize=24;crtNumbers.style.whiteSpace=WhiteSpace.Normal;crtNumbers.style.flexGrow=1;crtNumbers.style.alignSelf=Align.Center;row.Add(crtNumbers);
            }
            var spec=session.Evaluate();crtSchematic.Set(session,spec);
            float pressure=session.phase==SessionPhase.Build?PreparedPressure:session.TelemetryPressure;
            ClubLocaleView.Set(crtNumbers,"当前高度  "+(session.phase==SessionPhase.Flying?session.LiveHeight:0).ToString("F1")+" m\n\n起飞质量  "+(Mass*1000).ToString("F0")+" g\n\n压力  "+pressure.ToString("F0")+" 格\n\n稳定性  "+Mathf.RoundToInt(spec.stability*100)+"%\n\n最高纪录  "+session.bestHeight.ToString("F1")+" m");
        }
    }
}
