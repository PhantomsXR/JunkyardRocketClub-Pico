using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.XR;
namespace JunkyardRocketClub
{
    [Serializable] public sealed class SavedDesign
    {
        public string name="试验号", liquid="water", tape,gasId="air";
        public bool favorite;public string libraryId;public float bestHeight;
        public List<BuildNode> nodes=new List<BuildNode>();
        public int nozzleMode=1;
        public int version=1;
        public float preparedPressure;
        public bool saved;
        public float fill=.3f, power=.65f, launchAngle;
        public List<BlueprintPart> pieces=new List<BlueprintPart>();
        public static List<BlueprintPart> CopyParts(List<BlueprintPart> source)
        {
            var result=new List<BlueprintPart>();
            if(source!=null)foreach(var p in source)if(p!=null)result.Add(new BlueprintPart{
                id=p.id,finGroup=p.finGroup,slot=p.slot,freePose=p.freePose,position=p.position,rotation=p.rotation});
            return result;
        }
        public SavedDesign Copy()=>new SavedDesign{gasId=RocketGasDefinition.Normalize(gasId),nozzleMode=nozzleMode,nodes=BuildNode.CopyAll(nodes),favorite=favorite,libraryId=libraryId,bestHeight=bestHeight,version=version,preparedPressure=preparedPressure,name=name,liquid=liquid,tape=tape,saved=saved,fill=fill,power=power,launchAngle=launchAngle,pieces=CopyParts(pieces)};
        public static bool SameParts(SavedDesign a,SavedDesign b,PartKind kind,RocketPartDefinition[] catalog)
        {
            var unused=new List<BlueprintPart>();
            bool InKind(BlueprintPart p)=>Array.Find(catalog,d=>d.id==p.id)?.kind==kind;
            foreach(var p in b.pieces)if(InKind(p))unused.Add(p);
            foreach(var p in a.pieces)if(InKind(p))
            {
                int match=unused.FindIndex(q=>q.id==p.id&&q.freePose==p.freePose&&
                    (p.freePose?Vector3.Distance(p.position,q.position)<.001f&&Quaternion.Angle(p.rotation,q.rotation)<.1f:q.slot==p.slot));
                if(match<0)return false;unused.RemoveAt(match);
            }
            return unused.Count==0;
        }
    }
    public sealed partial class WorkshopSession
    {
        IReadOnlyList<FlightReport> experimentReports;string experimentReportsPath;
        void RememberExperimentReports(IReadOnlyList<FlightReport> reports){experimentReports=reports;experimentReportsPath=progress.SavePath;}
        IReadOnlyList<FlightReport> PriorExperimentReports
        {
            get
            {
                if(experimentReports==null||experimentReportsPath!=progress.SavePath)RememberExperimentReports(FlightReportArchive.Read(progress.SavePath).flights);
                return experimentReports;
            }
        }
        [Serializable] sealed class NodeList {public List<BuildNode> nodes;}
        static readonly string[] DesignNames={"试验号","轻量号","稳稳号","载货号"};
        public string ActiveDesignName=>string.IsNullOrWhiteSpace(progress?.data.heightDesignName)?SelectedDesign?.name??"试验号":progress.data.heightDesignName;
        public SavedDesign SelectedDesign=>progress?.data.designs[progress.data.selectedDesign];
        public string DesignLabel=>progress==null?"方案 A":"方案 "+(progress.data.selectedDesign==0?"A":"B")+" · "+SelectedDesign.name;
        public bool CanStoreDesign=>CanChangeMission&&bottle;
        public bool CanLoadDesign=>CanChangeMission&&SelectedDesign!=null&&SelectedDesign.saved;
        public bool CanCompareReports=>phase==SessionPhase.Result&&LastReport!=null&&PreviousReport!=null&&
            LastReport.HasFlight&&PreviousReport.HasFlight&&LastReport.landed&&PreviousReport.landed;
        public bool ShowingComparison {get;private set;}
        public SavedDesign CaptureDesign()
        {
            var state=new SavedDesign{gasId=RocketGasDefinition.Normalize(gasId),nozzleMode=nozzleMode,nodes=heightWorkshop?heightWorkshop.Build.Capture():new List<BuildNode>(),preparedPressure=heightWorkshop?heightWorkshop.PreparedPressure:0,name=heightWorkshop?ActiveDesignName:SelectedDesign?.name??"试验号",saved=bottle!=null,
                liquid=liquid?liquid.id:"water",fill=fill,power=launchPower,launchAngle=launchAngle,tape=tape?tape.id:null};
            if(bottle)state.pieces.Add(new BlueprintPart{id=bottle.definition.id,slot=-1});
            foreach(var p in installed)state.pieces.Add(new BlueprintPart{id=p.definition.id,slot=p.slot,
                finGroup=p.finGroup,freePose=true,position=p.assemblyPosition,rotation=p.assemblyRotation});
            return state;
        }
        public bool CurrentMatchesSaved
        {
            get
            {
                var saved=SelectedDesign;if(saved==null||!saved.saved)return false;var current=CaptureDesign();
                if(RocketGasDefinition.Normalize(current.gasId)!=RocketGasDefinition.Normalize(saved.gasId)||current.nozzleMode!=saved.nozzleMode||Mathf.Abs(current.preparedPressure-saved.preparedPressure)>.01f||current.liquid!=saved.liquid||(current.tape??"")!=(saved.tape??"")||Mathf.Abs(current.fill-saved.fill)>.005f||Mathf.Abs(current.power-saved.power)>.001f||Mathf.Abs(current.launchAngle-saved.launchAngle)>.01f)return false;
                if(JsonUtility.ToJson(new NodeList{nodes=current.nodes})!=JsonUtility.ToJson(new NodeList{nodes=saved.nodes}))return false;
                foreach(var kind in new[]{PartKind.Bottle,PartKind.Nose,PartKind.Fin,PartKind.Nozzle,PartKind.Weight})
                    if(!SavedDesign.SameParts(current,saved,kind,shop.catalog))return false;
                return true;
            }
        }
        public void ReloadFlightReports()
        {
            LastReport=null;PreviousReport=null;ShowingComparison=false;
            var reports=FlightReportArchive.Read(progress.SavePath).flights;
            RememberExperimentReports(reports);
            if(reports.Count>0)LastReport=reports[reports.Count-1];
            for(int i=reports.Count-2;i>=0;i--)if(reports[i].HasFlight&&reports[i].landed){PreviousReport=reports[i];break;}
            RefreshRepeatSummary(reports);
        }
        public void SelectDesign(XRNode? hand=null)
        {
            if(phase==SessionPhase.Result){ToggleComparison(hand);return;}
            if(!CanChangeMission||progress==null)return;
            progress.data.selectedDesign=1-progress.data.selectedDesign;progress.Save();
            Notify(DesignLabel+(SelectedDesign.saved?" · 可读取":" · 尚未保存"));feedback.Play("tap",buildPosition,hand);
        }
        public void StoreDesign(XRNode? hand=null)
        {
            if(!CanStoreDesign)return;
            progress.data.designs[progress.data.selectedDesign]=CaptureDesign();SaveBlueprint();
            Notify(DesignLabel+"已保存 · 位置、液体与气压一同保留");feedback.Play("snap",buildPosition,hand);
        }
        public void RenameDesign(string name)
        {
            if(!CanChangeMission||SelectedDesign==null||string.IsNullOrWhiteSpace(name))return;
            name=name.Trim();SelectedDesign.name=name.Substring(0,Mathf.Min(8,name.Length));progress.Save();
        }
        public void CycleDesignName(XRNode? hand=null)
        {
            if(!CanChangeMission||SelectedDesign==null)return;
            RenameDesign(DesignNames[(Array.IndexOf(DesignNames,SelectedDesign.name)+1)%DesignNames.Length]);
            Notify(DesignLabel);feedback.Play("tap",buildPosition,hand);
        }
        public bool LoadDesign(XRNode? hand=null)
        {
            if(!CanLoadDesign)return false;
            return RestoreDesign(SelectedDesign,hand);
        }
        public bool RestoreDesign(SavedDesign source,XRNode? hand=null)
        {
            if(!CanChangeMission||source==null||!source.saved)return false;
            var design=source.Copy();design.nodes??=new List<BuildNode>();
            if(heightWorkshop){foreach(var p in design.pieces)p.id=HeightPartCatalog.MigrateId(p.id);design.tape=HeightPartCatalog.MigrateId(design.tape);}
            if(heightWorkshop&&heightWorkshop.Friends&&!heightWorkshop.Friends.CheckMaterials(design))return false;
            if(!CanRestoreDesign(design)){Notify("蓝图含缺失或未拥有的零件；当前设计已保留。");return false;}
            BeginDesignEdit();if(heightWorkshop)progress.data.heightDesignName=HeightBlueprintLibrary.CleanName(design.name);ClearAssembly();
            progress.data.buildNodes=BuildNode.CopyAll(design.nodes);progress.data.blueprint=SavedDesign.CopyParts(design.pieces);progress.data.water=design.fill;
            progress.data.gasId=RocketGasDefinition.Normalize(design.gasId);progress.data.liquid=design.liquid;progress.data.launchPower=design.power;progress.data.tape=design.tape;
            nozzleMode=design.nozzleMode;fill=design.fill;launchPower=design.power;launchAngle=design.launchAngle;liquid=Array.Find(WorkshopAssets.Active.liquids,l=>l.id==design.liquid);
            RestoreBlueprint();if(heightWorkshop)heightWorkshop.RestorePreparation(design.preparedPressure);SaveBlueprint();Notify(DesignLabel+"已读取 · 可撤销这次读取");feedback.Play("snap",buildPosition,hand);return true;
        }
        public bool ValidateDesign(SavedDesign design)
        {if(design==null||!design.saved)return false;design.nodes??=new List<BuildNode>();return CanRestoreDesign(design);}
        bool CanRestoreDesign(SavedDesign design)
        {
            if(!RocketGasDefinition.Known(design.gasId)||design.nozzleMode<0||design.nozzleMode>2||design.version!=1||!float.IsFinite(design.preparedPressure)||design.preparedPressure<0||design.preparedPressure>HeightCareerRules.Active.maximumPressure||design.pieces==null||design.pieces.Count==0||!float.IsFinite(design.fill)||!float.IsFinite(design.power)||
                !float.IsFinite(design.launchAngle)||design.launchAngle<0||design.launchAngle>15||design.fill<0||design.fill>.85f||design.power<.45f||design.power>.85f||
                !Array.Exists(WorkshopAssets.Active.liquids,l=>l.id==design.liquid))return false;
            int[] counts=new int[8];var slots=new HashSet<int>();
            foreach(var p in design.pieces)
            {
                if(p==null)return false;
                var d=Array.Find(shop.catalog,x=>x.id==p.id);
                if(!d||(!progress.Owns(d)&&!IsLoan(d))||d.kind==PartKind.Tape||d.kind==PartKind.Connector||d.kind==PartKind.Utility)return false;
                counts[(int)d.kind]++;
                if(d.kind==PartKind.Fin||d.kind==PartKind.Weight)
                {if(p.slot<0||p.slot>99||!slots.Add(p.slot)||!float.IsFinite(p.position.sqrMagnitude)||!float.IsFinite(p.rotation.x*p.rotation.x+p.rotation.y*p.rotation.y+p.rotation.z*p.rotation.z+p.rotation.w*p.rotation.w))return false;}
            }
            if(heightWorkshop)
            {
                var root=Array.Find(shop.catalog,d=>design.pieces.Any(p=>p.id==d.id)&&d.kind==PartKind.Bottle);
                if(!root||!HeightBuildGraph.Validate(design.nodes,root,shop.catalog,out _)||design.nodes.Any(n=>!progress.Owns(Array.Find(shop.catalog,d=>d.id==n.definitionId))))return false;
                foreach(var p in design.pieces)
                {
                    var d=Array.Find(shop.catalog,x=>x.id==p.id);if(!p.freePose||(d.kind!=PartKind.Fin&&d.kind!=PartKind.Weight))continue;
                    float norm=p.rotation.x*p.rotation.x+p.rotation.y*p.rotation.y+p.rotation.z*p.rotation.z+p.rotation.w*p.rotation.w;
                    float radius=new Vector2(p.position.x,p.position.z).magnitude;
                    if(radius<.025f||radius>.16f||p.position.y< -root.height*.4f-.001f||p.position.y>root.height*.26f+.001f||norm<.99f||norm>1.01f)return false;
                }

            }
            var tapeDefinition=Array.Find(shop.catalog,d=>d.id==design.tape);
            return counts[0]==1&&counts[1]<=1&&counts[2]<=MaxAccessoryCount&&counts[3]<=1&&counts[5]<=MaxAccessoryCount&&
                (string.IsNullOrEmpty(design.tape)||(tapeDefinition&&tapeDefinition.kind==PartKind.Tape&&progress.Owns(tapeDefinition)));
        }
        public void ToggleComparison(XRNode? hand=null)
        {if(!CanCompareReports)return;ShowingComparison=!ShowingComparison;feedback.Play("tap",buildPosition,hand);}
    }
}
