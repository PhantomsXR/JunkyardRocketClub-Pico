using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace JunkyardRocketClub
{
    [Serializable] public sealed class FlightSample
    {
        public float time, height, tilt, pressure, water, mass,gasMass,gasTemperature;
        public Vector3 position, velocity, angularVelocity;
    }
    [Serializable] public sealed class FlightEvent
    {
        public string kind, partId;
        public float time, height, distance, massBefore, massAfter, stabilityBefore, stabilityAfter,liquidDiscarded;
    }
    [Serializable] public sealed partial class FlightReport
    {
        public string flightId, missionId, missionTitle, liquidId, completedUtc, failure;
        public const int CurrentPhysicsVersion=12;
        public int buildCost,physicsVersion,earnedCoins;
        public HeightReward economyReward;
        public string economyContractId;
        public float previousBestHeight,targetHeight;
        public bool wasRecord;
        public SavedDesign design;
        public string designLabel;
        public string focusGoalId,focusGoalTitle;
        public string comparisonType;
        // Research may compare two valid trials with other launches between.
        // Keep its evidence separate from the result's adjacent-flight comparison.
        public string liquidComparisonBaselineId;
        public string liquidComparisonReason;
        public List<string> researchCompleted=new List<string>(),designRewards=new List<string>();
        public RocketSpec launchSpec;
        public float launchMass, initialPayload, retainedPayload, peak, duration, poweredDuration,
            maximumAscentTilt, maximumHorizontalDistance, landingSpeed;
        public float waterPoweredDuration,gasPoweredDuration;float lastObservedTime;
        public bool landed, completed, missionSucceeded, automaticPressure;
        public List<FlightSample> samples=new List<FlightSample>();
        public List<FlightEvent> events=new List<FlightEvent>();
        float nextSample;bool ascentEnded;
        public int DetachedCount=>events.FindAll(e=>e.kind=="PART_DETACHED"||e.kind=="CONNECTION_FAILED"||e.kind=="TANK_BURST").Count;
        public int SeparatedCount=>events.FindAll(e=>e.kind=="AUTO_SEPARATED").Count;
        public bool HasFlight=>samples.Count>1;
        public void Observe(RocketFlight flight, Vector3 up, Vector3 angularVelocity, bool powered)
        {
            peak=Mathf.Max(peak,flight.position.y);duration=flight.elapsed;
            float tilt=Vector3.Angle(up,Vector3.up);
            // A coast between delayed stages is still part of the launch ascent.
            if(flight.peak>.4f&&flight.elapsed>.15f&&flight.velocity.y<=0&&!flight.HasPendingPropulsion&&!flight.HasThrust)ascentEnded=true;
            if(!ascentEnded&&flight.velocity.y>.1f)maximumAscentTilt=Mathf.Max(maximumAscentTilt,tilt);
            maximumHorizontalDistance=Mathf.Max(maximumHorizontalDistance,new Vector2(flight.position.x,flight.position.z).magnitude);
            float delta=Mathf.Max(0,flight.elapsed-lastObservedTime);lastObservedTime=flight.elapsed;
            if(powered)poweredDuration+=delta;if(flight.WaterThrust>.001f)waterPoweredDuration+=delta;if(flight.GasThrust>.001f)gasPoweredDuration+=delta;
            if(flight.elapsed<nextSample||samples.Count>=512)return;
            nextSample=flight.elapsed+.05f;
            samples.Add(new FlightSample{time=flight.elapsed,height=flight.position.y,tilt=tilt,
                pressure=flight.RemainingPressure,water=flight.water,mass=flight.CurrentMass,gasMass=flight.StoredGasMass,gasTemperature=flight.GasTemperature,
                position=flight.position,velocity=flight.velocity,angularVelocity=angularVelocity});
        }
        public bool WaterLanding=>events.Exists(e=>e.kind=="WATER_CONTACT");
        public string ObservationText=>!HasFlight ? "未取得飞行数据" :
            "上升倾角 "+maximumAscentTilt.ToString("F0")+"° · 偏移 "+maximumHorizontalDistance.ToString("F1")+" m\n"+
            "推进 "+poweredDuration.ToString("F2")+" s · 脱落 "+DetachedCount+" 件"+(WaterLanding?" · 落水":"");
        public string Advice(WorkshopMission mission)
        {
            if(failure=="BOTTLE BURST")return "瓶体爆裂：降低压力，或提高瓶体耐压。";
            if(events.Exists(e=>e.kind=="TANK_BURST"))return "副瓶耐受超限：降低压力，或更换更强的瓶体。";
            if(events.Exists(e=>e.kind=="CONNECTION_FAILED"))return "连接件承载超限：换更强连接架，或减小喷口爆发力。";
            if(!landed)return "本次飞行提前结束；重试以取得完整报告。";
            if(DetachedCount>0)return "实际尾翼脱落：降低压力，或换更强的尾翼。";
            if(!string.IsNullOrEmpty(BottleImpactStatus))return BottleImpactStatus+"，返回改配后需补充瓶体。";
            if(mission.kind==MissionKind.TargetRing&&!missionSucceeded)return "观察穿环偏差；先只改一档发射角，再做原样复测。";
            if(events.Exists(e=>e.kind=="AUTO_SEPARATED"&&e.liquidDiscarded>.005f))return "分离时仍有推进液被抛弃：尝试延后分离，再比较高度。";
            if(maximumAscentTilt>30&&launchSpec.units?.Length>1)return "存在明显偏心力矩：检查左右喷口对称性，或调整配重。";
            if(maximumAscentTilt>30)return "上升明显偏斜：试着把尾翼向后移动并均匀摆放。";
            if(mission.kind==MissionKind.Budget&&buildCost>mission.budget)return "先减少材料费用，再比较飞行高度。";
            if(mission.kind==MissionKind.Payload&&retainedPayload+.00001f<mission.requiredPayload)return "从取料架借用配重，至少安装 26 g。";
            if(mission.kind==MissionKind.HeightWindow&&peak>mission.maximumHeight)return "最高点超出目标；先降低一档气压再比较。";
            if(failure=="LOW THRUST")return launchSpec.fill<=.001f ? "本次没有液体；先加入液体再比较。" :
                "未明显离架；试着改变液量或喷嘴，观察起飞变化。";
            if(mission.id=="height-club"&&targetHeight>peak&&launchSpec.pressure<launchSpec.strength*.5f)return "起飞推力偏低：增加一档压力，再比较高度和稳定性。";
            if(mission.id=="height-club"&&targetHeight>peak)return "保持其余设置，只改变水量或喷嘴，继续比较高度。";
            return missionSucceeded ? "保留设计，再做一次原样复测。" : "只改变液量、气压或一个零件，再比较实际结果。";
        }
        public List<string> ChangesFrom(FlightReport previous,RocketPartDefinition[] catalog)
        {
            var changes=new List<string>();if(previous==null)return changes;
            if(RocketGasDefinition.Normalize(launchSpec.gasId)!=RocketGasDefinition.Normalize(previous.launchSpec.gasId))changes.Add("气体");
            if(liquidId!=previous.liquidId)changes.Add("液体");
            if(Mathf.RoundToInt(launchSpec.fill*100)!=Mathf.RoundToInt(previous.launchSpec.fill*100))changes.Add("液量");
            if(automaticPressure&&previous.automaticPressure&&design!=null&&previous.design!=null)
            {if(Mathf.Abs(design.power-previous.design.power)>.001f)changes.Add("气压档位");}
            else if(automaticPressure!=previous.automaticPressure||Mathf.RoundToInt(launchSpec.pressure)!=Mathf.RoundToInt(previous.launchSpec.pressure))changes.Add("气压调校");
            if(design!=null&&previous.design!=null)
            {
                foreach(var kind in new[]{PartKind.Bottle,PartKind.Nose,PartKind.Fin,PartKind.Nozzle,PartKind.Weight,PartKind.Connector,PartKind.Utility})
                    if(!SavedDesign.SameParts(design,previous.design,kind,catalog))changes.Add(WorkshopShop.CategoryName(kind)+"或摆放");
                if(Mathf.Abs(design.launchAngle-previous.design.launchAngle)>.01f)changes.Add("发射角");
                if((design.tape??"")!=(previous.design.tape??""))changes.Add("加固");
                if(design.nozzleMode!=previous.design.nozzleMode)changes.Add("喷口档位");
                if(!HeightBlueprintLibrary.SameNodes(design,previous.design))changes.Add("多瓶结构或自动时序");
            }
            return changes;
        }
        public string ChangesText(FlightReport previous,RocketPartDefinition[] catalog)
        {
            var changes=ChangesFrom(previous,catalog);
            if(design==null||previous?.design==null)return "旧报告缺少构筑快照 · 可比较飞行测量";
            return changes.Count==0?"构筑与设置相同 · 检查重复试射差异":"变更 "+changes.Count+" 项："+string.Join("、",changes);
        }
        public string ComparisonCaution(FlightReport previous,RocketPartDefinition[] catalog)
        {
            if(previous==null)return "完成两次试射后可查看对比。";
            if(physicsVersion!=previous.physicsVersion)return "飞行模型已更新；可查看测量差异，请在当前版本重新复测。";
            if(missionId!=previous.missionId)return "任务已改变；这里比较飞行测量，任务结果分别判定。";
            if(design==null||previous.design==null)return "旧报告没有完整构筑信息；再次试射后可比较设计。";
            return ChangesFrom(previous,catalog).Count>1?"同时改变多项；结果反映综合影响，可再只改一项试射。":"这是两次实际试射；再重复一次，验证变化是否稳定。";
        }
        public string Comparison(FlightReport previous)
        {
            if(previous==null||!HasFlight||!previous.HasFlight)return "首份飞行报告";
            return "较上次 "+(peak-previous.peak).ToString("+0.0;-0.0;0.0")+" m · 起飞质量 "+
                ((launchMass-previous.launchMass)*1000).ToString("+0;-0;0")+" g";
        }
    }
    [Serializable] public sealed class FlightReportArchive
    {
        public int version=1;
        public List<FlightReport> flights=new List<FlightReport>();
        static string ArchivePath(string savePath)=>Path.Combine(Path.GetDirectoryName(savePath),
            Path.GetFileName(savePath).StartsWith("height-")?"height-flight-reports.json":"club-flight-reports.json");
        public static FlightReportArchive Read(string savePath)
        {
            string path=ArchivePath(savePath);
            bool height=Path.GetFileName(savePath).StartsWith("height-");
            string legacy=Path.Combine(Path.GetDirectoryName(savePath),"club-flight-reports.json");
            foreach(var candidate in height?new[]{path,path+".bak",legacy,legacy+".bak"}:new[]{path,path+".bak"})
            {
                try{if(!File.Exists(candidate))continue;var archive=JsonUtility.FromJson<FlightReportArchive>(File.ReadAllText(candidate));
                    if(archive?.flights==null)continue;
                    archive.flights.RemoveAll(f=>f==null||(height&&f.missionId!="height-club"));foreach(var f in archive.flights){f.samples??=new List<FlightSample>();f.events??=new List<FlightEvent>();}
                    return archive;}
                catch(Exception e) when(e is IOException||e is ArgumentException||e is UnauthorizedAccessException){ }
            }
            return new FlightReportArchive();
        }
        public static void Append(string savePath,FlightReport report)
        {
            string path=ArchivePath(savePath);
            try
            {
                var archive=Read(savePath);
                if(archive.flights.Exists(r=>r.flightId==report.flightId))return;
                archive.flights.Add(report);if(archive.flights.Count>20)archive.flights.RemoveAt(0);
                Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path+".tmp",JsonUtility.ToJson(archive,true));
                if(File.Exists(path))File.Replace(path+".tmp",path,path+".bak");else File.Move(path+".tmp",path);
            }
            catch(Exception e) when(e is IOException||e is UnauthorizedAccessException||e is ArgumentException)
            { Debug.LogWarning("Flight report could not be saved: "+e.Message); }
        }
    }
}
