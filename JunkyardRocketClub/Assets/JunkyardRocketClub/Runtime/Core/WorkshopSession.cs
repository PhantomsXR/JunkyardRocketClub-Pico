using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.XR;

namespace JunkyardRocketClub
{
    public sealed partial class WorkshopSession : MonoBehaviour
    {
        public SessionPhase phase=SessionPhase.Build;
        public FeedbackDirector feedback;
        public WorkshopRig rig;
        public WorkshopPump pump;
        [System.NonSerialized] public ClubProgress progress;
        public WorkshopShop shop;
        public HeightWorkshop heightWorkshop;
        public XRTabletopWorkshop Tabletop {get;internal set;}
        public bool DedicatedTabletop {get;internal set;}
        public WorkshopAssemblyInspection inspection;
        public const int MaxAccessoryCount=12;
        public TMP_Text statusText,statsText,resultText,pressureText,heightText,waterText,liquidInfoText;
        public Transform pressureNeedle,launchButton,preview;
        public LineRenderer flightPlot;
        public readonly List<WorkshopPart> parts=new List<WorkshopPart>();
        public WorkshopPart bottle;
        public int nozzleMode=1;
        public string gasId="air";
        public float pressure,fill=.30f,bestHeight,lastHeight;
        public float WaterThrust=>flight?.WaterThrust??0;
        public float GasThrust=>flight?.GasThrust??0;
        public float StoredGasMass=>flight?.StoredGasMass??0;
        public bool LiveThrust=>flight!=null&&flight.HasThrust;
        public bool PendingPropulsion=>flight!=null&&flight.HasPendingPropulsion;
        public bool IsSettling=>physicsFlight&&physicsFlight.IsSettling;
        public Vector3 LiveVelocity=>flight!=null?flight.velocity:Vector3.zero;
        public float CountdownRemaining=>countdown;
        public float LivePeak=>flight!=null?flight.peak:0;
        public float LiveHeight=>flight!=null?flight.position.y:0;
        public string LastFailure {get;private set;}
        public string LastLaunchBlockReason {get;private set;}
        public int LastEarned {get;private set;}
        public FlightReport CurrentReport {get;private set;}
        public FlightReport LastReport {get;private set;}
        public FlightReport PreviousReport {get;private set;}
        public WorkshopMission Mission=>heightWorkshop?HeightWorkshop.HeightMission:WorkshopMission.All[progress==null?0:progress.data.activeMission];
        public bool HasCustomNozzle=>installed.Exists(p=>!p.flightDetached&&p.definition.kind==PartKind.Nozzle);
        public bool CanContinueMission=>LastReport?.missionSucceeded==true&&!progress.CampaignCompleted;
        public bool CanChangeMission=>CanEdit&&(!heightWorkshop||heightWorkshop.CanAssemble)&&(!inspection||!inspection.Pending)&&!parts.Exists(p=>p.IsHeld);
        public int BuildCost
        {get{int cost=(bottle?bottle.definition.buildCost:0)+(heightWorkshop&&heightWorkshop.Build?heightWorkshop.Build.Cost:0);foreach(var p in installed)cost+=p.definition.buildCost;
          if(reinforced)cost+=tape?tape.buildCost:5;return cost;}}
        public float PayloadMass
        {get{float mass=0;foreach(var p in installed)if(!p.flightDetached&&p.definition.kind==PartKind.Weight)mass+=p.definition.mass;return mass;}}
        // Club weights are reusable loan materials for workshop tasks.
        public bool IsLoan(RocketPartDefinition definition)=>!heightWorkshop&&definition.kind==PartKind.Weight;
        public void CycleMission(XRNode? hand=null)
        {Notify("任务按完成顺序推进 · 达成后继续下一项");}
        void BeginFlightReport()
        {
            ShowingComparison=false;
            CurrentReport=new FlightReport{physicsVersion=FlightReport.CurrentPhysicsVersion,design=CaptureDesign(),designLabel=DesignLabel,flightId=flightId,missionId=Mission.id,missionTitle=Mission.title,
                targetHeight=heightWorkshop?(progress.NextHeightMilestone?.height??0):Mission.minimumHeight,previousBestHeight=bestHeight,liquidId=liquid?liquid.id:"water",buildCost=BuildCost,initialPayload=PayloadMass,retainedPayload=PayloadMass,
                economyContractId=heightWorkshop?progress.SelectedContract?.id:null,approvedMaterialCost=ApprovedMaterialCost,
                approvedPropellantCost=ApprovedPropellantCost,approvedConsumableValue=ApprovedConsumableValue,approvedPropellantKey=ApprovedPropellantKey,
                materials=heightWorkshop?CaptureMaterialManifest():null};
            if(heightWorkshop)
            {
                var goal=HeightExperimentGoals.Current(progress);
                CurrentReport.focusGoalId=goal.id;CurrentReport.focusGoalTitle=goal.title;CurrentReport.targetHeight=goal.height;
            }
        }
        public bool LastWasRecord {get;private set;}
        public string Notice=>Time.time<notifyUntil?notification:null;
        public RocketLiquidDefinition liquid;
        public float launchPower=.65f,launchAngle;
        public Quaternion LaunchRotation=>Quaternion.Euler(0,0,-launchAngle);
        public bool autoPreparing {get;private set;}
        public bool reinforced;
        public RocketPartDefinition tape;
        public bool IsPaused {get;private set;}
        public bool IsTransferring {get;private set;}
        public float TransferProgress {get;private set;}=1;
        public bool TransferToLaunch {get;private set;}
        public bool CanEdit=>!Repeating && !IsPaused && !IsTransferring && phase==SessionPhase.Build && pressure<=.01f&&(!heightWorkshop||!heightWorkshop.Friends||!heightWorkshop.Friends.Active||heightWorkshop.Friends.Editing);
        public readonly Vector3 buildPosition=new Vector3(0,1.19f,.1f);
        Vector3 mountedLaunchPosition=new Vector3(0,1.1f,5.5f);
        public Vector3 launchPosition=>mountedLaunchPosition;
        readonly List<WorkshopPart> installed=new List<WorkshopPart>();
        public float TelemetryPressure=>phase==SessionPhase.Flying&&flight!=null?flight.RemainingPressure:pressure;
        public float VisibleWaterFraction=>(phase==SessionPhase.Flying||phase==SessionPhase.Result)&&flight!=null?Mathf.Clamp01(flight.water/Mathf.Max(.01f,Evaluate().capacityLitres)):phase==SessionPhase.Result?0:fill;
        public float LiquidFractionFor(WorkshopPart part)
        {
            if(flight!=null&&flight.HasUnits&&(phase==SessionPhase.Flying||phase==SessionPhase.Result||part.flightDetached))
                return flight.UnitFill(part==bottle?"root":heightWorkshop.Build.PartId(part));
            return VisibleWaterFraction;
        }
        readonly float[] waterLevels={0,.15f,.3f,.5f,.85f};
        readonly int[] finOrder={0,4,8,2,6,10};
        readonly Vector3[] plotPoints=new Vector3[64];
        RocketFlight flight;
        float countdown,uiTimer,notifyUntil,previewUntil,recordHeight;
        int countdownBeat,plotCount;
        string notification,result;
        string flightId;
        bool restoring;
        
        Coroutine transfer;
        RocketPhysics physicsFlight;
        RocketPartDefinition previewDefinition;
        GameObject ghost;
        float nextMist;
        Vector3 rocketScale;
        float needleAngle=125,needleVelocity;

        void Start()
        {
            progress=new ClubProgress(heightWorkshop?System.IO.Path.Combine(Application.persistentDataPath,"height-club-save-v1.json"):null,heightWorkshop);bestHeight=progress.data.best;fill=progress.data.water;
            if(heightWorkshop)HeightPartCatalog.Migrate(progress.data);

            nozzleMode=progress.data.nozzleMode;liquid=System.Array.Find(WorkshopAssets.Active.liquids,d=>d.id==progress.data.liquid)??WorkshopAssets.Active.liquids[0];launchPower=progress.data.launchPower;launchAngle=progress.data.launchAngle;
            feedback.soundVolume=progress.data.muted?0:.7f;if(!rig.desktop&&!rig.touch)rig.SetSeatLift(progress.data.seatLift);
            RestoreBlueprint();ReloadFlightReports();
            if(heightWorkshop)
            {
                heightWorkshop.RestorePreparation(progress.data.preparedPressure);
                if(!bottle&&progress.data.settled.Count==0&&progress.data.blueprint.Count==0)
                {
                    var starterBottle=System.Array.Find(shop.catalog,d=>d.id=="B02");
                    var starterNozzle=System.Array.Find(shop.catalog,d=>d.id=="P02");
                    if(starterBottle)heightWorkshop.Install(starterBottle,1);
                    if(starterNozzle)heightWorkshop.Install(starterNozzle,1);
                    Notify("为这枚半成品装上尾翼，然后准备第一次发射");
                }
            }
            shop?.Refresh();RefreshUI();
        }
        public void Register(WorkshopPart part){part.instanceNumber=parts.Count+1;parts.Add(part);WorkshopLooseLayout.Park(part);}
        public bool TryInstall(WorkshopPart part,bool desktop=false)
        {
            if(heightWorkshop&&(!heightWorkshop.CanAssemble||!progress.Owns(part.definition)||part.definition.kind==PartKind.Connector||part.definition.kind==PartKind.Utility))return false;
            if(!CanEdit || part.IsHeld && desktop)return false;
            if(heightWorkshop&&heightWorkshop.Friends&&!part.attached&&!(part.definition.kind==PartKind.Bottle?heightWorkshop.Friends.CanInstallCore(part.definition,1):heightWorkshop.Friends.CanAddMaterial(part.definition)))return false;
            if(part.definition.kind==PartKind.Bottle)
            {
                if(!desktop && Vector3.Distance(part.transform.position,buildPosition)>.28f)return false;
                if(bottle==part){Place(part,transform,buildPosition,Quaternion.identity,false);return true;}BeginDesignEdit();
                if(bottle && bottle!=part)ClearAssembly();
                bottle=part;part.attached=true;
                Place(part,transform,buildPosition,Quaternion.identity,false);
                part.SnapFeedback();feedback.AssemblyAudio(part.definition,part.transform.position);Notify(heightWorkshop?"瓶体已就绪 · 配件任选，完成后添加动力":"BOTTLE READY • ADD A NOZZLE AND FINS");RefreshUI();SaveBlueprint();return true;
            }
            if(!bottle){Notify("PLACE A BOTTLE ON THE BUILD STAND FIRST");return false;}
            if(part.definition.kind==PartKind.Tape)
            {
                if(!desktop && Vector3.Distance(part.transform.position,bottle.transform.position)>.25f)return false;
                if(reinforced){Notify("SEAM ALREADY REINFORCED");return false;}
                BeginDesignEdit();reinforced=true;tape=part.definition;
                WorkshopPolishedArt.AppliedReinforcement(bottle.definition,bottle.transform);
                part.ReturnHome();feedback.Play("snap",bottle.transform.position);Notify("SEAM REINFORCED • A LITTLE STRONGER, A LITTLE HEAVIER");RefreshUI();SaveBlueprint();return true;
            }
            var slot=FindSlot(part,desktop,out var localPosition,out var rotation);
            if(slot<0){Notify(part.definition.kind==PartKind.Fin?"尾翼位置太近或已达 "+MaxAccessoryCount+" 片；可换个高度与角度":"接口已有零件，先拆下再替换");feedback.Play("fail",part.transform.position);return false;}
            if(!desktop && Vector3.Distance(part.transform.position,bottle.transform.TransformPoint(localPosition))>.16f)return false;
            BeginDesignEdit();part.attached=true;part.finGroup=null;part.slot=slot;installed.Add(part);
            Place(part,bottle.transform,localPosition,rotation,true);
            preview.gameObject.SetActive(false);
            feedback.AssemblyAudio(part.definition,part.transform.position);
            part.SnapFeedback();
            if(heightWorkshop&&part.definition.kind==PartKind.Fin)heightWorkshop.ArrangeFins(localPosition.y);
            Notify(ClubText.Part(part.definition)+"已固定 · 可抓取重新摆放");RefreshUI();SaveBlueprint();return true;
        }
        void Place(WorkshopPart part,Transform parent,Vector3 position,Quaternion rotation,bool local)
        {
            part.workbenchLoose=false;part.pointerParked=false;part.flightDetached=false;part.transform.SetParent(parent,false);
            if(local)part.transform.localPosition=position;else part.transform.position=position;
            part.transform.localRotation=rotation;part.body.isKinematic=true;part.body.useGravity=false;part.body.interpolation=RigidbodyInterpolation.None;
            part.assemblyPosition=part.transform.localPosition;part.assemblyRotation=rotation;part.body.interpolation=RigidbodyInterpolation.None;
            part.body.position=part.transform.position;part.body.rotation=part.transform.rotation;
        }
        public Pose DesktopMountPose(RocketPartDefinition definition,int index=0,int quantity=1)
        {
            float height=bottle.definition.height;
            if(definition.kind==PartKind.Nose)return new Pose(Vector3.up*height*.5f,Quaternion.identity);
            if(definition.kind==PartKind.Nozzle)return new Pose(Vector3.down*(height*.5f+.03f),Quaternion.identity);
            if(definition.kind==PartKind.Tape)return new Pose(Vector3.down*.08f,Quaternion.identity);
            float angle=definition.kind==PartKind.Fin?index*360f/Mathf.Max(1,quantity):finOrder[index%6]*30+(index/6)*30;
            return new Pose(new Vector3(Mathf.Cos(angle*Mathf.Deg2Rad)*.067f,-height*.25f+(index/6)*.08f,Mathf.Sin(angle*Mathf.Deg2Rad)*.067f),Quaternion.Euler(0,-angle,0));
        }
        int FindSlot(WorkshopPart part,bool desktop,out Vector3 position,out Quaternion rotation)
        {
            rotation=Quaternion.identity;position=Vector3.zero;
            var kind=part.definition.kind;
            if(kind==PartKind.Nose || kind==PartKind.Nozzle)
            {
                foreach(var p in installed)if(p.definition.kind==kind && p!=part)return -1;
                position=kind==PartKind.Weight?new Vector3(0,.07f,-.073f):Vector3.up*(kind==PartKind.Nose?bottle.definition.height*.5f:-bottle.definition.height*.5f-.03f);
                return kind==PartKind.Nose?100:kind==PartKind.Nozzle?101:102;
            }
            int count=0;foreach(var p in installed)if(p.definition.kind==kind)count++;
            if(count>=MaxAccessoryCount)return -1;
            int token=0;while(installed.Exists(p=>p.slot==token))token++;
            var local=bottle.transform.InverseTransformPoint(part.transform.position);
            float angle=desktop?finOrder[count%6]*30+(count/6)*30:Mathf.Atan2(local.z,local.x)*Mathf.Rad2Deg;
            // Continuous circumferential/vertical placement; only the bottle surface is constrained.
            float height=desktop?-bottle.definition.height*.25f+(count/6)*.08f:Mathf.Clamp(local.y,-bottle.definition.height*.40f,bottle.definition.height*.26f);
            position=new Vector3(Mathf.Cos(angle*Mathf.Deg2Rad)*.067f,height,Mathf.Sin(angle*Mathf.Deg2Rad)*.067f);
            if(desktop&&kind!=PartKind.Fin){var pose=DesktopMountPose(part.definition,count,count+1);position=pose.position;rotation=pose.rotation;}
            foreach(var p in installed)if(p.definition.kind==kind&&Vector3.Distance(p.assemblyPosition,position)<.045f)return -1;
            if(!desktop)rotation=Quaternion.Inverse(bottle.transform.rotation)*part.transform.rotation;else if(kind==PartKind.Fin)rotation=Quaternion.Euler(0,-angle,0);return token;
        }

        public void Preview(WorkshopPart part)
        {
            if(previewDefinition!=part.definition)
            {
                preview.localScale=Vector3.one;
                previewDefinition=part.definition;if(ghost){ghost.SetActive(false);ghost.transform.SetParent(null);Destroy(ghost);}
                ghost=WorkshopArt.PartVisual(part.definition,preview);
                foreach(var renderer in ghost.GetComponentsInChildren<Renderer>(true))renderer.sharedMaterial=WorkshopAssets.Get<Material>("Materials/Ghost");
                preview.GetComponent<Renderer>().enabled=false;preview.localScale=Vector3.one;
            }
            if(part.definition.kind==PartKind.Bottle){ShowPreview(buildPosition,Quaternion.identity);return;}
            if(!bottle)return;
            if(part.definition.kind==PartKind.Tape){ShowPreview(bottle.transform.position,Quaternion.identity);return;}
            if(FindSlot(part,false,out var pos,out var rot)>=0 && Vector3.Distance(part.transform.position,bottle.transform.TransformPoint(pos))<.25f)
                ShowPreview(bottle.transform.TransformPoint(pos),bottle.transform.rotation*rot);
        }
        void ShowPreview(Vector3 position,Quaternion rotation)
        {preview.position=position;preview.rotation=rotation;preview.gameObject.SetActive(true);previewUntil=Time.time+.08f;}
        public void Detach(WorkshopPart part,bool returnHome=false)
        {
            if(heightWorkshop&&!heightWorkshop.CanAssemble)return;
            if(!CanEdit||!part.attached)return;if(heightWorkshop&&heightWorkshop.Build.OwnsPart(part)){heightWorkshop.Build.Remove(heightWorkshop.Build.PartId(part));return;}BeginDesignEdit();installed.Remove(part);part.attached=false;part.slot=-1;
            part.transform.SetParent(transform,true);part.body.isKinematic=!part.IsHeld;part.body.useGravity=part.IsHeld;part.body.interpolation=RigidbodyInterpolation.Interpolate;part.body.detectCollisions=true;
            part.workbenchLoose=!returnHome;if(returnHome)part.ReturnHome();feedback.Play("unsnap",part.transform.position);RefreshUI();SaveBlueprint();
        }
        public RocketSpec Evaluate()
        {
            var spec=new RocketSpec{gasId=RocketGasDefinition.Normalize(gasId),dryMass=bottle?bottle.definition.mass:0,capacityLitres=bottle?bottle.definition.capacity:.5f,
                hasNozzle=bottle!=null&&!heightWorkshop,nozzleArea=.000045f,fill=fill,pressure=pressure,liquidDensity=liquid?liquid.density:1,flowEfficiency=liquid?liquid.flowEfficiency:1,drag=bottle?bottle.definition.drag:.5f,strength=bottle?bottle.definition.strength:80};
            Vector2 symmetry=Vector2.zero;float area=0,balance=0,noseDrag=1;
            void AccumulateFin(WorkshopPart p,Vector3 local,float parentHeight)
            {
                spec.finCount++;float effective=p.definition.finArea*Mathf.Lerp(.45f,1.25f,Mathf.InverseLerp(parentHeight*.26f,-parentHeight*.4f,local.y))*Mathf.Cos(Mathf.DeltaAngle(0,p.assemblyRotation.eulerAngles.z)*Mathf.Deg2Rad);area+=effective;
                spec.finStrength=spec.finStrength>0?Mathf.Min(spec.finStrength,p.definition.strength):p.definition.strength;
                symmetry+=new Vector2(local.x,local.z).normalized*effective;
                spec.drag+=Mathf.Abs(Mathf.DeltaAngle(0,p.assemblyRotation.eulerAngles.z))*.005f;
            }
            foreach(var p in installed)
            {
                if(p.flightDetached)continue;
                spec.dryMass+=p.definition.mass;
                if(p.definition.kind==PartKind.Nozzle){spec.hasNozzle=true;spec.nozzleArea=p.definition.nozzleArea*(p.definition.id=="P04"?new[]{.6f,1f,1.5f}[nozzleMode]:1);}
                if(p.definition.kind==PartKind.Fin)
                {
                    AccumulateFin(p,p.MountPosition,bottle.definition.height);
                    spec.drag+=p.definition.drag;
                }
                if(p.definition.kind==PartKind.Nose)noseDrag=p.definition.drag;
                if(p.definition.kind==PartKind.Weight)balance+=p.definition.finArea*Mathf.InverseLerp(-bottle.definition.height*.4f,bottle.definition.height*.26f,p.assemblyPosition.y);
            }
            if(heightWorkshop)foreach(var node in heightWorkshop.Build.Nodes.Where(n=>heightWorkshop.Build.Definition(n).kind==PartKind.Fin))
            {
                var part=heightWorkshop.Build.PartFor(node.instanceId);if(!part||part.flightDetached)continue;
                var parent=heightWorkshop.Build.Nodes.FirstOrDefault(n=>n.instanceId==node.parentId);
                var at=parent==null?Vector3.zero:heightWorkshop.Build.Position(parent);var parentDefinition=parent==null?bottle.definition:heightWorkshop.Build.Definition(parent);
                AccumulateFin(part,part.MountPosition-at,parentDefinition.height);
            }
            var symmetryScore=area>.0001f?1f-Mathf.Clamp01(symmetry.magnitude/area):0;
            spec.drag*=noseDrag;
            spec.stability=Mathf.Clamp01(Mathf.Clamp01(area*24f)*symmetryScore+balance);
            if(reinforced){spec.dryMoment+=Vector3.down*.08f*(tape?tape.mass:.012f);spec.dryMass+=tape?tape.mass:.012f;spec.strength+=tape?tape.strength:12f;}

            foreach(var p in installed)if(!p.flightDetached)spec.dryMoment+=p.MountPosition*p.definition.mass;
            if(heightWorkshop)heightWorkshop.Build.Augment(ref spec);
            return spec;
        }
        public void CycleWater(XRNode? hand=null)
        {
            if(heightWorkshop&&!heightWorkshop.CanAddPower)return;
            if(IsPaused || phase==SessionPhase.Flying || phase==SessionPhase.Countdown || phase==SessionPhase.Result)return;
            if(pressure>.01f){Notify("VENT FIRST TO CHANGE WATER");return;}
            int current=0;for(int i=0;i<waterLevels.Length;i++)if(Mathf.Abs(fill-waterLevels[i])<.01f)current=i;
            BeginDesignEdit();fill=waterLevels[(current+1)%waterLevels.Length];feedback.Play("tap",buildPosition,hand);RefreshUI();SaveBlueprint();
        }
        public void SelectLiquid(RocketLiquidDefinition value,XRNode? hand=null)
        {
            if(heightWorkshop&&progress.SupportActive&&value.id!="water")return;
            if(heightWorkshop&&!heightWorkshop.CanAddPower)return;
            if(!CanEdit)return;BeginDesignEdit();liquid=value;if(heightWorkshop)heightWorkshop.ResetAirCharge();RefreshUI();SaveBlueprint();feedback.Play("tap",buildPosition,hand);
            Notify(heightWorkshop?value.title+" · 密度 "+value.density.ToString("F2")+" kg/L · 流量效率 "+(value.flowEfficiency*100).ToString("F0")+"%":value.title+" · "+value.description);
        }
        public void Pour(RocketLiquidDefinition value,float amount,XRNode? hand=null)
        {
            if(heightWorkshop&&!heightWorkshop.CanAddPower)return;
            if(!CanEdit||!bottle)return;
            heightWorkshop?.ResetAirCharge();
            if(liquid!=value){liquid=value;fill=0;}
            fill=Mathf.Min(.85f,fill+amount);if(heightWorkshop?.XRUI){heightWorkshop.XRUI.RefreshNow();}else if(heightWorkshop?.UI?.XRWorkspaceEnabled==true)heightWorkshop.UI.RefreshXRPreparationNow();else RefreshUI();
        }
        public void CyclePower(XRNode? hand=null)
        {if(!CanEdit)return;BeginDesignEdit();launchPower=launchPower<.6f?.65f:launchPower<.75f?.8f:.5f;SaveBlueprint();RefreshUI();feedback.Play("tap",buildPosition,hand);}
        public void QuickLaunch(XRNode? hand=null)
        {
            if(heightWorkshop){heightWorkshop.Advance(hand);return;}
            if(!CanEdit)return;Mount(hand);if(phase==SessionPhase.Mounted){CurrentReport.automaticPressure=true;autoPreparing=true;StartCoroutine(PrepareAndLaunch(hand));}
        }
        System.Collections.IEnumerator PrepareAndLaunch(XRNode? hand)
        {
            while(IsTransferring)yield return null;
            if(phase!=SessionPhase.Mounted){autoPreparing=false;yield break;}
            // Pad supplies compressed air. Carbonation is a bounded, deliberately cartoon game modifier.
            float target=Mathf.Min(Evaluate().strength*.85f,Evaluate().strength*launchPower+(liquid?liquid.carbonation:0));
            float elapsed=0;while(elapsed<.45f&&phase==SessionPhase.Mounted)
            {elapsed+=Time.deltaTime;pressure=Mathf.Lerp(0,target,Mathf.Clamp01(elapsed/.45f));yield return null;}
            autoPreparing=false;if(phase==SessionPhase.Mounted)Launch(hand);
        }
        public void Mount(XRNode? hand=null)
        {
            if(heightWorkshop&&!heightWorkshop.CanMount){Notify("先完成动力准备，并确认发射台载重");return;}
            if(IsPaused || IsTransferring || phase!=SessionPhase.Build)return;
            if(inspection&&!inspection.PrepareLaunch())return;
            if(!bottle){Notify("放入瓶体即可试射；其他配件均可选装。");feedback.Play("fail",buildPosition,hand);return;}
            foreach(var part in parts)if(part.attached&&part.IsHeld){Notify("RELEASE ALL PARTS BEFORE LOADING THE PAD");return;}
            if(heightWorkshop)
            {
                var stand=GetComponent<WorkshopLaunchStand>();if(stand&&stand.Surfaces.Length>0&&!(Tabletop&&Tabletop.FreeRoom&&Tabletop.FreeRoom.Active))
                {
                    var bounds=heightWorkshop.Build.LocalBounds();float lowest=float.PositiveInfinity;
                    for(int i=0;i<8;i++)
                    {var corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));lowest=Mathf.Min(lowest,(LaunchRotation*corner).y);}
                    // Start outside solid release hardware, including long nozzles and low fins.
                    // Cache this datum for the whole flight, even if a stage is later shed.
                    mountedLaunchPosition=new Vector3(0,Mathf.Max(1.1f,stand.Bounds.max.y-lowest+.025f),5.5f);
                }
            }
            phase=SessionPhase.Mounted;
            LastLaunchBlockReason=null;
            flightId=System.Guid.NewGuid().ToString("N");BeginFlightReport();SaveBlueprint();
            MoveRocket(launchPosition);
            foreach(var part in parts)if(part.attached)part.Lock(true);
            preview.gameObject.SetActive(false);Notify("火箭已上架 · 自动供气或手动微调");feedback.Play("snap",launchPosition,hand);RefreshUI();
        }
        public bool AddPump(XRNode? hand=null)
        {
            if(heightWorkshop)return heightWorkshop.Pump(hand);
            if(IsPaused || IsTransferring || (phase!=SessionPhase.Mounted && phase!=SessionPhase.Pumping))return false;
            phase=SessionPhase.Pumping;
            // Later targets unlock a stronger workshop pump, keeping normal preparation under 16 strokes.
            pressure+=4.4f*(progress!=null&&progress.data.goals>=4?1.5f:1f)/Mathf.Max(.3f,1f-fill);
            var spec=Evaluate();
            feedback.Play("pump",pump?pump.transform.position:buildPosition,hand, .85f+Mathf.Clamp01(pressure/spec.strength)*.5f);
            pump?.Pulse();
            if(pressure>spec.strength*1.23f)
            {
                BurstBottle();
                Finish(0,"BOTTLE BURST","Lower pressure or use the sturdier bottle.");feedback.Play("fail",launchPosition,hand);
            }
            else if(pressure>spec.strength)Notify("DANGER • VENT OR LAUNCH NOW");
            else if(pressure>spec.strength*.75f)Notify("RISKY • WATCH THE SEAMS");
            RefreshUI();return true;
        }
        public void Vent(XRNode? hand=null)
        {
            if(IsPaused || phase==SessionPhase.Flying || phase==SessionPhase.Result)return;
            ClearMaterialApproval();
            autoPreparing=false;
            if(heightWorkshop)heightWorkshop.OnVented();
            pressure=0;phase=SessionPhase.Build;countdown=0;pump?.CancelStroke();
            foreach(var p in parts)if(p.attached)p.Lock(false);
            if(bottle)MoveRocket(buildPosition);
            feedback.Play("vent",buildPosition,hand);Notify("PRESSURE RELEASED • SAFE TO EDIT");RefreshUI();
        }
        public void Launch(XRNode? hand=null)
        {
            if(IsPaused||IsTransferring)return;
            if(phase==SessionPhase.Countdown){Vent(hand);return;}
            if((phase!=SessionPhase.Mounted && phase!=SessionPhase.Pumping) || pressure<12f)
            {Notify("LOAD THE PAD AND PUMP FIRST");return;}
            if(bottle.IsHeld){Notify("RELEASE THE ROCKET FIRST");return;}
            phase=SessionPhase.Countdown;countdown=3f;countdownBeat=4;result=null;recordHeight=bestHeight;RefreshUI();
            if(CurrentReport!=null&&!(Tabletop&&Tabletop.Tutorial&&Tabletop.Tutorial.Practicing))heightWorkshop?.Highlights?.Begin(CurrentReport);
        }
        void Liftoff()
        {
            var snapshot=WithWeather(Evaluate());
            if(heightWorkshop&&CurrentReport?.materials!=null){CurrentReport.materials.gasId=snapshot.gasId;CurrentReport.materials.fill=snapshot.fill;CurrentReport.materials.pressure=snapshot.pressure;}
            if(heightWorkshop&&!progress.BeginMaterialFlight(CurrentReport,out string inventoryError))
            {
                float prepared=heightWorkshop.PreparedPressure;
                Vent();heightWorkshop.RestorePreparation(prepared);SaveBlueprint();
                LastLaunchBlockReason=inventoryError;Debug.LogWarning("JRC_LAUNCH_BLOCKED "+inventoryError);
                Notify(inventoryError);RefreshUI();return;
            }
            ClearMaterialApproval();
            heightWorkshop?.Highlights?.Liftoff();
            phase=SessionPhase.Flying;flight=new RocketFlight(snapshot);plotCount=0;rocketScale=bottle.transform.localScale;
            CurrentReport.launchSpec=snapshot;CurrentReport.launchMass=flight.CurrentMass;
            if(flight.finished){if(flight.failure=="BOTTLE BURST")BurstBottle();MaterialStationaryFailure(flight.failure);Finish(0,flight.failure,null);return;}
            physicsFlight=bottle.GetComponent<RocketPhysics>();if(!physicsFlight)physicsFlight=bottle.gameObject.AddComponent<RocketPhysics>();
            heightWorkshop?.Build.BeginFlight();physicsFlight.Launch(this,flight,snapshot);
            // Spray follows actual liquid propulsion, not the rocket's whole trajectory.
            feedback.ClearWaterJet();nextMist=Time.time;
            feedback.Play("launch",launchPosition,XRNode.RightHand);
            if(flight.finished)Finish(0,flight.failure,"Check the nozzle and pressure.");
        }
        void Update()
        {
            if(IsPaused)return;
            if(preview && Time.time>previewUntil)preview.gameObject.SetActive(false);
            if(phase==SessionPhase.Build && bottle && !bottle.IsHeld)
            {if(!IsTransferring){bottle.body.position=buildPosition+(inspection?inspection.RootOffset:Vector3.zero);bottle.body.rotation=Quaternion.identity;}}
            if(phase==SessionPhase.Countdown)
            {
                countdown-=Time.deltaTime;int beat=Mathf.CeilToInt(countdown);
                if(beat!=countdownBeat && beat>0){countdownBeat=beat;feedback.Play("count",launchPosition,null,.8f+(3-beat)*.12f);if(!heightWorkshop)feedback.Halo(launchPosition-Vector3.up*.2f,WorkshopArt.Orange,.25f);}
                if(countdown<=0)Liftoff();
            }
            if(phase==SessionPhase.Flying && flight!=null)
            {
                physicsFlight.Snapshot();
                bool snapshotMotor=flight.CurrentSpec.motorDuration>0;
                if(flight.HasThrust&&(flight.water>.0001f||snapshotMotor)&&Time.time>=nextMist)
                {
                    nextMist=Time.time+.025f;
                    if(flight.HasUnits)
                    {
                        foreach(var jet in flight.ActiveJets)
                            feedback.WaterJet(bottle.transform.TransformPoint(jet.position-Vector3.up*.055f),-bottle.transform.up,LiveVelocity,liquid?liquid.color:new Color(.38f,.91f,1),Mathf.Clamp(Mathf.Sqrt(2*Mathf.Max(0,jet.pressure)),3,24));
                    }
                    else feedback.WaterJet(bottle.transform.position-bottle.transform.up*(bottle.definition.height*.5f+.085f),
                        -bottle.transform.up,LiveVelocity,snapshotMotor?WorkshopArt.Orange:liquid?liquid.color:new Color(.38f,.91f,1),
                        Mathf.Clamp(Mathf.Sqrt(2*Mathf.Max(0,flight.RemainingPressure)),3,24));
                }
                if(flight.finished)
                {
                    Finish(flight.peak,flight.failure,null);
                }
            }
            if(pressureNeedle)
            {
                float target=Mathf.Lerp(125,-125,Mathf.Clamp01(pressure/Mathf.Max(1,Evaluate().strength*1.23f)));
                needleAngle=Mathf.SmoothDampAngle(needleAngle,target,ref needleVelocity,.055f);pressureNeedle.localRotation=Quaternion.Euler(0,0,needleAngle);
            }
            uiTimer+=Time.deltaTime;if(uiTimer>.1f){uiTimer=0;RefreshUI();UpdatePlot();}
        }
        void UpdatePlot()
        {
            if(phase!=SessionPhase.Flying || flightPlot==null)return;
            int index=Mathf.Min(63,Mathf.FloorToInt(flight.elapsed*5));
            plotPoints[index]=new Vector3(index/63f*.75f,Mathf.Clamp01(flight.position.y/Mathf.Max(20,flight.peak*1.1f))*.32f,0);
            if(index>=plotCount){plotCount=index+1;flightPlot.positionCount=plotCount;}
            for(int i=0;i<plotCount;i++)flightPlot.SetPosition(i,plotPoints[i]);
        }
        void Finish(float height,string failure,string advice)
        {
            if(phase==SessionPhase.Result)return;
            lastHeight=Mathf.Max(0,height);pressure=0;phase=SessionPhase.Result;

            float weatherBest=progress.BestForWeather(CurrentReport?.launchSpec.weather);
            bool record=!progress.SupportActive&&lastHeight>weatherBest+.05f;
            int earned=heightWorkshop?0:
                progress.Settle(flightId,lastHeight,failure=="BOTTLE BURST");bestHeight=progress.data.best;
            LastFailure=failure;LastEarned=earned;LastWasRecord=record;
            CurrentReport??=new FlightReport{flightId=flightId,missionId=Mission.id,missionTitle=Mission.title,buildCost=BuildCost};
            CurrentReport.peak=lastHeight;CurrentReport.failure=failure;CurrentReport.retainedPayload=PayloadMass;
            CurrentReport.previousBestHeight=weatherBest;CurrentReport.wasRecord=record;CurrentReport.earnedCoins=earned;CurrentReport.completed=true;CurrentReport.completedUtc=System.DateTime.UtcNow.ToString("o");
            if(heightWorkshop)
            {
                CurrentReport.CaptureClubComparison(LastReport,shop.catalog);
                if(!progress.data.heightResearch.Contains("water-control"))CurrentReport.CaptureLiquidComparison(PriorExperimentReports,shop.catalog);
            }
            if(heightWorkshop){earned=progress.SettleEconomy(CurrentReport,shop.catalog);bestHeight=progress.data.best;}
            CurrentReport.missionSucceeded=heightWorkshop?HeightExperimentGoals.ForReport(CurrentReport).Meets(CurrentReport):Mission.Succeeded(CurrentReport);
            if(!heightWorkshop)earned+=progress.RewardMission(flightId,CurrentReport.missionId,CurrentReport.missionSucceeded);LastEarned=earned;
            if(LastReport!=null&&LastReport.HasFlight&&LastReport.landed)PreviousReport=LastReport;LastReport=CurrentReport;
            if(heightWorkshop){LastReport.earnedCoins=earned;heightWorkshop.Library.Record(LastReport);}
            FlightReportArchive.Append(progress.SavePath,LastReport);
            PreserveExhibit(LastReport);var reports=FlightReportArchive.Read(progress.SavePath).flights;RememberExperimentReports(reports);RefreshRepeatSummary(reports);
            result=Mission.ResultText(LastReport)+"\n"+lastHeight.ToString("F1")+" m  +"+earned+" 金币\n"+
                LastReport.ObservationText+"\n"+LastReport.Advice(Mission);
            shop?.Refresh();
            // Let the actual contact read before the club acknowledges the result.
            StartCoroutine(ResultAcknowledgement(CurrentReport,CurrentReport.missionSucceeded||record?"record":failure!=null?"fail":"tap"));
            RefreshUI();
        }
        System.Collections.IEnumerator ResultAcknowledgement(FlightReport completed,string key)
        {
            yield return new WaitForSeconds(.55f);
            if(phase!=SessionPhase.Result||CurrentReport!=completed)yield break;
            var point=buildPosition+Vector3.up*.5f;
            if(Tabletop?.Workspace?.UI?.Toolkit?.HandlesResultRewardAudio(completed)==true)
            {if(key=="record")feedback.RecordCelebration(point);}
            else feedback.Play(key,point);
        }
        public void Retry(XRNode? hand=null,bool advanceMission=true)
        {
            if(IsPaused || phase!=SessionPhase.Result)return;
            feedback.ClearWaterJet();
            feedback.Flight?.ResetEffects();
            if(!heightWorkshop&&advanceMission&&LastReport?.missionSucceeded==true)progress.AdvanceCampaign();
            phase=SessionPhase.Build;pressure=0;flight=null;result=null;ShowingComparison=false;
            if(physicsFlight)physicsFlight.Stop();
            foreach(var part in installed)if(part.flightDetached)
            {part.body.linearVelocity=Vector3.zero;part.body.angularVelocity=Vector3.zero;
             part.body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
             Place(part,bottle.transform,part.assemblyPosition,part.assemblyRotation,true);}
            CurrentReport=null;ResetRocketAtBench();
            foreach(var part in parts)if(part)HeightMaterialDamageVisual.Reset(part.Visual);
            if(heightWorkshop)heightWorkshop.OnRetry();
            if(bottle&&rocketScale!=Vector3.zero)bottle.transform.localScale=rocketScale;
            foreach(var part in parts)if(part.attached){part.body.detectCollisions=true;part.ResetPresentation();}
            pump?.CancelStroke();feedback.Play("snap",buildPosition,hand);Notify(heightWorkshop?(LastReport?.MaterialDamageNotice??"已返回组装"):"YOUR DESIGN IS BACK • CHANGE ONE THING AND TRY AGAIN");RefreshUI();
        }
        void ResetRocketAtBench()
        {
            if(transfer!=null){StopCoroutine(transfer);transfer=null;}IsTransferring=false;
            if(!bottle)return;var body=bottle.body;
            if(!body.isKinematic){body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;body.isKinematic=true;body.useGravity=false;
            body.position=buildPosition;body.rotation=Quaternion.identity;bottle.transform.SetPositionAndRotation(buildPosition,Quaternion.identity);
            foreach(var part in parts)if(part.attached)part.SyncAssemblyPose();
        }
        void BurstBottle()
        {
            var pieces=parts.Where(p=>p.attached&&!p.flightDetached).ToArray();
            feedback.Flight?.BottleBurst(bottle.transform.position,bottle.definition.color,Vector3.zero,pieces);
            CurrentReport?.events.Add(new FlightEvent{kind="BOTTLE_BURST",time=flight?.elapsed??0,height=flight?.position.y??0});
        }
        void MoveRocket(Vector3 destination)
        {
            if(transfer!=null)StopCoroutine(transfer);
            if(physicsFlight)physicsFlight.Stop();
            TransferToLaunch=destination==launchPosition;
            if(Tabletop&&Tabletop.FreeRoom&&Tabletop.FreeRoom.Active)
            {
                var rotation=TransferToLaunch?LaunchRotation:Quaternion.identity;bottle.body.isKinematic=true;bottle.body.useGravity=false;bottle.body.position=destination;bottle.body.rotation=rotation;bottle.transform.SetPositionAndRotation(destination,rotation);
                foreach(var part in parts)if(part.attached)part.SyncAssemblyPose();TransferProgress=1;IsTransferring=false;transfer=null;return;
            }
            TransferProgress=0;IsTransferring=true;transfer=StartCoroutine(Transfer(destination));
        }
        System.Collections.IEnumerator Transfer(Vector3 destination)
        {
            var from=bottle.body.position;var rotation=bottle.body.rotation;var destinationRotation=destination==launchPosition?LaunchRotation:Quaternion.identity;
            bottle.body.isKinematic=true;bottle.body.useGravity=false;
            float elapsed=0;float duration=Tabletop?.72f:heightWorkshop?.85f:.65f;
            while(elapsed<duration)
            {
                elapsed+=Time.fixedDeltaTime;float t=Mathf.Clamp01(elapsed/duration);float ease=t*t*(3-2*t);
                TransferProgress=ease;
                if(Tabletop)
                {
                    var at=t>=.5f?destination:from;var facing=t>=.5f?destinationRotation:rotation;
                    bottle.body.position=at;bottle.body.rotation=facing;bottle.transform.SetPositionAndRotation(at,facing);
                    foreach(var part in parts)if(part.attached)part.SyncAssemblyPose();
                }
                else{bottle.body.MovePosition(Vector3.Lerp(from,destination,ease)+Vector3.up*Mathf.Sin(t*Mathf.PI)*.22f);bottle.body.MoveRotation(Quaternion.Slerp(rotation,destinationRotation,ease));}
                yield return new WaitForFixedUpdate();
            }
            bottle.body.position=destination;bottle.body.rotation=destinationRotation;
            bottle.transform.SetPositionAndRotation(destination,destinationRotation);
            foreach(var part in parts)if(part.attached)part.SyncAssemblyPose();
            TransferProgress=1;IsTransferring=false;transfer=null;RefreshUI();
        }
        public void ClearAssembly()
        {
            if(heightWorkshop&&heightWorkshop.Build)heightWorkshop.Build.Clear();
            inspection?.Close(true,false);
            feedback.ClearWaterJet();
            feedback.Flight?.ResetEffects();
            if(transfer!=null){StopCoroutine(transfer);transfer=null;IsTransferring=false;}
            if(physicsFlight)physicsFlight.Stop();
            foreach(var p in installed){p.attached=false;p.ReturnHome();}installed.Clear();
            if(bottle){var seam=bottle.transform.Find("Reinforced seam");if(seam)Destroy(seam.gameObject);var window=bottle.transform.Find("Water window");if(window)Destroy(window.gameObject);bottle.attached=false;bottle.ReturnHome();}
            bottle=null;reinforced=false;tape=null;
        }
        public void Recall(XRNode? hand=null)
        {if(!CanEdit)return;foreach(var p in parts)if(!p.attached)p.ReturnHome();Notify("LOOSE PARTS RETURNED TO THE RACK");}
        public event System.Action<string> NotificationPosted;
        public void Notify(string message){notification=message;notifyUntil=Time.time+3f;NotificationPosted?.Invoke(message);}
        public void SaveBlueprint()
        {
            if(progress==null||restoring||EditingAssemblyPose)return;
            var bp=progress.data.blueprint;bp.Clear();
            if(bottle)bp.Add(new BlueprintPart{id=bottle.definition.id,slot=-1});
            foreach(var p in installed)bp.Add(new BlueprintPart{id=p.definition.id,finGroup=p.finGroup,slot=p.slot,freePose=true,position=p.assemblyPosition,rotation=p.assemblyRotation});
            progress.data.nozzleMode=nozzleMode;
            if(heightWorkshop){progress.data.preparedPressure=heightWorkshop.PreparedPressure;progress.data.buildNodes=heightWorkshop.Build.Capture();}
            progress.data.gasId=RocketGasDefinition.Normalize(gasId);progress.data.liquid=liquid?liquid.id:"water";progress.data.launchPower=launchPower;progress.data.water=fill;progress.data.launchAngle=launchAngle;progress.data.tape=tape?tape.id:null;progress.Save();
        }
        void RestoreBlueprint()
        {
            gasId=RocketGasDefinition.Normalize(progress.data.gasId);
            restoring=true;
            foreach(var item in progress.data.blueprint)
            {
                var def=System.Array.Find(shop.catalog,d=>d.id==item.id);if(!def||(!progress.Owns(def)&&!IsLoan(def)))continue;
                WorkshopPart part=parts.Find(p=>p.definition==def&&!p.attached);
                if(!part){part=WorkshopPart.Spawn(def,this,new Vector3(-1.8f,1.2f,0));}
                if((def.kind==PartKind.Fin||def.kind==PartKind.Weight)&&bottle)
                {
                    if(item.slot<0||item.slot>100||installed.Exists(p=>p.slot==item.slot)||installed.FindAll(p=>p.definition.kind==def.kind).Count>=MaxAccessoryCount)continue;
                    part.attached=true;part.finGroup=item.finGroup;part.slot=item.slot;installed.Add(part);float angle=item.slot*30;
                    Place(part,bottle.transform,item.freePose?item.position:Quaternion.Euler(0,angle,0)*new Vector3(.067f,-bottle.definition.height*.25f,0),item.freePose?item.rotation:Quaternion.Euler(0,angle,0),true);
                }
                else TryInstall(part,true);
            }
            var tapeDef=System.Array.Find(shop.catalog,d=>d.id==progress.data.tape);
            if(tapeDef&&progress.Owns(tapeDef)&&bottle)
            {var roll=parts.Find(p=>p.definition==tapeDef);if(!roll){roll=WorkshopPart.Spawn(tapeDef,this,new Vector3(-1.8f,1.2f,0));}TryInstall(roll,true);}
            if(heightWorkshop)heightWorkshop.Build.Restore(progress.data.buildNodes);
            restoring=false;notification=null;notifyUntil=0;
        }
        public void SeatHeight(XRNode? hand=null)
        {if(progress==null)return;float lift=progress.data.seatLift+.25f;if(lift>.5f)lift=0;progress.data.seatLift=lift;rig.SetSeatLift(lift);progress.Save();Notify("SEATED HEIGHT OFFSET: "+lift.ToString("F2")+" m");}
        public void ToggleSound(XRNode? hand=null)
        {progress.data.muted=!progress.data.muted;liquid=System.Array.Find(WorkshopAssets.Active.liquids,d=>d.id==progress.data.liquid)??WorkshopAssets.Active.liquids[0];launchPower=progress.data.launchPower;launchAngle=progress.data.launchAngle;
            feedback.soundVolume=progress.data.muted?0:.7f;progress.Save();Notify(progress.data.muted?"SOUND OFF":"SOUND ON");}
        public void RefreshUI()
        {
            var spec=Evaluate();
            if(statusText)ClubLocaleView.Set(statusText,phase==SessionPhase.Countdown?"LAUNCH IN "+Mathf.CeilToInt(countdown)+" • PRESS TO CANCEL":Time.time<notifyUntil?notification:
                phase==SessionPhase.Build?(!bottle?"PICK A BOTTLE • PLACE IT ON THE TEAL STAND":"瓶体已就绪 · 所有配件可选 · 按发射试射"):
                phase==SessionPhase.Mounted||phase==SessionPhase.Pumping?(pressure>=spec.strength*.6f?"READY TO LAUNCH • WATCH PRESSURE • VENT TO EDIT":"PULL PUMP UP, PUSH ALL THE WAY DOWN"):phase==SessionPhase.Flying?"WATCH IT FLY! • YOUR DESIGN DOES THE WORK":"CHANGE ONE THING • TRY AGAIN");
            if(statsText)ClubLocaleView.Set(statsText,"BUILD CHECK\n"+((spec.dryMass+spec.capacityLitres*fill)*1000).ToString("F0")+" g    "+spec.finCount+" FINS\n"+(spec.stability>.65f?"STABLE":spec.stability>.3f?"WOBBLY":"NEEDS BALANCE")+"\n"+(HasCustomNozzle?"自选喷嘴":"原瓶口 · 可试射")+"\nBEST "+bestHeight.ToString("F1")+" m");
            if(liquidInfoText&&liquid)ClubLocaleView.Set(liquidInfoText,(rig.touch?"液体补给 · 点罐查看\n":"液体补给 · 拿起倾倒\n")+liquid.title+" · "+liquid.description+"\n"+(rig.touch?"查看参数后选用并注入 30%":rig.desktop?"点击罐子装入 30%":"倾斜罐子，靠近瓶体上沿"));
            if(waterText)ClubLocaleView.Set(waterText,(liquid?liquid.title:"清水")+" "+Mathf.RoundToInt(fill*100)+"%");
            if(pressureText){ClubLocaleView.Set(pressureText,pressure.ToString("F0")+" 格");pressureText.color=pressure>spec.strength?new Color(.95f,.25f,.12f):pressure>spec.strength*.75f?new Color(.73f,.37f,.12f):WorkshopArt.Ink;}
            int goal=progress==null?0:progress.data.goals;
            if(resultText)ClubLocaleView.Set(resultText,result??(goal>=8?"CLUB CHAMPION!\nExperiment for a new record.":"TARGET "+(goal+1)+" / 8: "+ClubProgress.Targets[Mathf.Clamp(goal,0,7)]+" m\nReach it to unlock new parts.")+"\nCOINS: "+(progress==null?0:progress.data.coins));
            if(heightText)ClubLocaleView.Set(heightText,(flight!=null?flight.peak:lastHeight).ToString("F1")+" m\n"+(phase==SessionPhase.Flying?"LIVE ALTITUDE":"LAST FLIGHT"));
        }
        bool osPaused,focusLost,ownsPause;float resumeScale=1;
        void OnApplicationPause(bool paused){osPaused=paused;UpdatePause();}
        void OnApplicationFocus(bool focused){focusLost=!focused;UpdatePause();}
        void UpdatePause()
        {
            IsPaused=!Application.isEditor&&(osPaused||focusLost);pump?.CancelStroke();
            if(IsPaused&&!ownsPause){resumeScale=Time.timeScale;Time.timeScale=0;ownsPause=true;}
            else if(!IsPaused&&ownsPause){Time.timeScale=resumeScale;ownsPause=false;}
        }
        void OnDestroy(){if(ownsPause)Time.timeScale=resumeScale;}
    }
}
