using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed class HeightBlueprintLibrary:MonoBehaviour
    {
        [Serializable] sealed class Envelope {public int version=1;public string payload,checksum;}
        public const int MaxDesigns=16;
        SavedDesign deleted;int deletedIndex;
        public bool CanManage=>owner.CanAssemble||owner.CanAddPower||S.phase==SessionPhase.Result&&owner.PrimaryAvailable;
        public bool CanUndoDelete=>CanManage&&deleted!=null&&Designs.Count<MaxDesigns;
        public bool Delete(string id){if(!CanManage)return false;int index=S.progress.data.library.FindIndex(d=>d.libraryId==id);if(index<0)return false;deleted=S.progress.data.library[index].Copy();deletedIndex=index;S.progress.data.library.RemoveAt(index);S.progress.Save();return true;}
        public bool UndoDelete(){if(!CanUndoDelete)return false;S.progress.data.library.Insert(Mathf.Min(deletedIndex,Designs.Count),deleted);deleted=null;S.progress.Save();return true;}
        HeightWorkshop owner;WorkshopSession S=>owner.session;
        public void Setup(HeightWorkshop workshop){owner=workshop;}
        public IReadOnlyList<SavedDesign> Designs=>S.progress.data.library;
        public IReadOnlyList<FlightReport> Reports=>FlightReportArchive.Read(S.progress.SavePath).flights;
        public bool CanCapture=>S.bottle&&(owner.CanAssemble||owner.CanAddPower||S.phase==SessionPhase.Result&&owner.PrimaryAvailable);
        public SavedDesign SaveAs(string name)
        {
            if(!CanCapture||Designs.Count>=MaxDesigns){S.Notify("蓝图库已满或当前不能保存");return null;}
            var design=S.phase==SessionPhase.Result?S.LastReport.design.Copy():S.CaptureDesign();
            design.libraryId=Guid.NewGuid().ToString("N");design.name=CleanName(name);design.favorite=false;
            design.bestHeight=Reports.Where(r=>Same(design,r.design)).Select(r=>r.peak).DefaultIfEmpty(0).Max();
            S.progress.data.library.Add(design);S.progress.data.heightDesignName=design.name;S.progress.Save();S.Notify("已另存为 "+design.name);return design;
        }
        public static string CleanName(string name)
        {var clean=new string((name??"").Where(c=>!char.IsControl(c)&&c!='<'&&c!='>').Take(24).ToArray()).Trim();return clean.Length>0?clean:"新造法";}
        public bool Favorite(string id)
        {var d=Designs.FirstOrDefault(x=>x.libraryId==id);if(d==null||!CanManage)return false;d.favorite=!d.favorite;S.progress.Save();return true;}
        public bool Rename(string id,string name)
        {var d=Designs.FirstOrDefault(x=>x.libraryId==id);if(d==null||!CanManage)return false;d.name=CleanName(name);S.progress.Save();return true;}
        public SavedDesign Duplicate(string id)
        {
            var d=Designs.FirstOrDefault(x=>x.libraryId==id);if(d==null||!CanManage||Designs.Count>=MaxDesigns)return null;
            var copy=d.Copy();copy.libraryId=Guid.NewGuid().ToString("N");copy.name=CleanName(d.name+" 副本");copy.favorite=false;S.progress.data.library.Add(copy);S.progress.Save();return copy;
        }
        public bool Load(string id)
        {var d=Designs.FirstOrDefault(x=>x.libraryId==id);return d!=null&&Restore(d);}
        bool Restore(SavedDesign d){if(!CanManage)return false;if(owner.CanAddPower)owner.Back();if(owner.CanAssemble)return S.RestoreDesign(d);StartCoroutine(RestoreAfterRetry(d.Copy()));return true;}
        public bool RestoreReport(string flightId)
        {
            var report=Reports.FirstOrDefault(r=>r.flightId==flightId);if(report?.design==null)return false;
            return Restore(report.design);
        }
        IEnumerator RestoreAfterRetry(SavedDesign design)
        {S.Retry();while(S.IsTransferring)yield return null;S.RestoreDesign(design);}
        public static bool Same(SavedDesign a,SavedDesign b)
        {
            if(a==null||b==null||RocketGasDefinition.Normalize(a.gasId)!=RocketGasDefinition.Normalize(b.gasId)||a.nozzleMode!=b.nozzleMode||Mathf.Abs(a.fill-b.fill)>.001f||Mathf.Abs(a.preparedPressure-b.preparedPressure)>.01f||a.liquid!=b.liquid||(a.tape??"")!=(b.tape??"")||Mathf.Abs(a.launchAngle-b.launchAngle)>.01f)return false;
            string P(BlueprintPart p)=>p.id+":"+p.slot+":"+p.position.ToString("F4")+":"+p.rotation.ToString("F4");
            return a.pieces.Select(P).OrderBy(p=>p).SequenceEqual(b.pieces.Select(P).OrderBy(p=>p))&&NodeSignature(a.nodes)==NodeSignature(b.nodes);
        }
        static string NodeSignature(List<BuildNode> nodes)
        {
            if(nodes==null)return "";
            string Path(BuildNode n,int depth=0)
            {if(depth>HeightBuildGraph.MaxDepth)return "invalid";var parent=nodes.FirstOrDefault(p=>p.instanceId==n.parentId);return (parent==null?"root":Path(parent,depth+1))+"/"+n.socket+"="+n.definitionId;}
            return string.Join("|",nodes.Select(n=>Path(n)+n.offset.ToString("F4")+n.radialAngle.ToString("F2")+n.delay.ToString("F3")+n.separation.ToString("F3")+n.autoSeparate).OrderBy(s=>s));
        }
        public static bool SameNodes(SavedDesign a,SavedDesign b)=>a!=null&&b!=null&&NodeSignature(a.nodes)==NodeSignature(b.nodes);
        public void Record(FlightReport report)
        {foreach(var d in Designs)if(Same(d,report.design))d.bestHeight=Mathf.Max(d.bestHeight,report.peak);S.progress.Save();}
        static string Checksum(string text)
        {using var hash=SHA256.Create();return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(text)));}
        public string Export(SavedDesign design)
        {
            if(design==null||!design.saved)return "";
            var payload=JsonUtility.ToJson(design);var envelope=new Envelope{payload=payload,checksum=Checksum(payload)};
            return "JRC1:"+Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonUtility.ToJson(envelope)));
        }
        public bool Import(string code,out string error)
        {
            error="";if(!CanManage||Designs.Count>=MaxDesigns){error="请回到组装，或先使用现有蓝图槽";return false;}
            if(string.IsNullOrWhiteSpace(code)||code.Length>65536||!code.StartsWith("JRC1:")){error="蓝图码格式或长度无效";return false;}
            try
            {
                var text=Encoding.UTF8.GetString(Convert.FromBase64String(code.Substring(5).Trim()));var envelope=JsonUtility.FromJson<Envelope>(text);
                if(envelope==null||envelope.version!=1||envelope.payload==null||envelope.checksum!=Checksum(envelope.payload)){error="蓝图码校验失败或版本不兼容";return false;}
                var design=JsonUtility.FromJson<SavedDesign>(envelope.payload);
                if(design==null||!S.ValidateDesign(design)){error="蓝图含未解锁、缺失或不兼容零件";return false;}
                design.libraryId=Guid.NewGuid().ToString("N");design.name=CleanName(design.name);design.favorite=false;design.bestHeight=0;
                S.progress.data.library.Add(design);S.progress.Save();return true;
            }
            catch(Exception e) when(e is FormatException||e is ArgumentException||e is NullReferenceException)
            {error="无法读取蓝图码，当前构筑已保留";return false;}
        }
        public string Metrics(SavedDesign design)
        {
            if(design==null)return "未保存";float mass=0,capacity=0,area=0,balance=0;int cost=0,fins=0;Vector2 symmetry=Vector2.zero;
            var root=design.pieces.Select(p=>S.shop.catalog.FirstOrDefault(d=>d.id==p.id)).FirstOrDefault(d=>d&&d.kind==PartKind.Bottle);
            foreach(var p in design.pieces)
            {
                var d=S.shop.catalog.FirstOrDefault(x=>x.id==p.id);if(!d)continue;mass+=d.mass;cost+=d.buildCost;
                if(d.kind==PartKind.Bottle)capacity+=d.capacity;
                if(d.kind==PartKind.Fin&&root)
                {fins++;float effective=d.finArea*Mathf.Lerp(.45f,1.25f,Mathf.InverseLerp(root.height*.26f,-root.height*.4f,p.position.y))*Mathf.Cos(Mathf.DeltaAngle(0,p.rotation.eulerAngles.z)*Mathf.Deg2Rad);area+=effective;symmetry+=new Vector2(p.position.x,p.position.z).normalized*effective;}
                if(d.kind==PartKind.Weight&&root)balance+=d.finArea*Mathf.InverseLerp(-root.height*.4f,root.height*.26f,p.position.y);
            }
            foreach(var n in design.nodes??new List<BuildNode>())
            {var d=S.shop.catalog.FirstOrDefault(x=>x.id==n.definitionId);if(!d)continue;if(d.ability!=ModuleAbility.Spring)mass+=d.mass;cost+=d.buildCost;if(d.kind==PartKind.Bottle)capacity+=d.capacity;}
            var tape=S.shop.catalog.FirstOrDefault(d=>d.id==design.tape);if(tape){mass+=tape.mass;cost+=tape.buildCost;}
            var liquid=WorkshopAssets.Active.liquids.FirstOrDefault(l=>l.id==design.liquid);mass+=capacity*design.fill*(liquid?liquid.density:1)+RocketGasReservoir.StoredGasMass(capacity,design.fill,design.preparedPressure,design.gasId);
            float stability=Mathf.Clamp01(Mathf.Clamp01(area*24)*(area>.0001f?1-Mathf.Clamp01(symmetry.magnitude/area):0)+balance);
            return "成本 "+cost+" · 起飞 "+(mass*1000).ToString("F0")+" g · 稳定倾向 "+(stability*100).ToString("F0")+"%\n"+fins+" 片尾翼 · 水量 "+(design.fill*100).ToString("F0")+"% · 压力 "+design.preparedPressure.ToString("F0")+" 格 · 历史最高 "+design.bestHeight.ToString("F1")+" m";
        }
    }
}
