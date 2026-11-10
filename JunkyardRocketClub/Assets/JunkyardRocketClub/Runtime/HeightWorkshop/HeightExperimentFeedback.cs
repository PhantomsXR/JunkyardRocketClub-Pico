using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    public sealed class FlightMoment
    {
        public FlightEvent measurement;public string title;public int number;
        public string Caption=>number+" · "+measurement.time.ToString("F2")+" s  "+title;
    }
    public sealed partial class FlightReport
    {
        // Legacy snapshots without a known bottle count must not earn a single-bottle reward.
        public int BottleCount=>launchSpec.units?.Length>0?launchSpec.units.Length:design?.nodes?.Count==0&&design.pieces?.Count>0?1:int.MaxValue;
        public bool ComparableExperiment(FlightReport before)=>before!=null&&HasFlight&&before.HasFlight&&
            physicsVersion==before.physicsVersion&&missionId==before.missionId&&design!=null&&before.design!=null;
        public string ExperimentChangeText(FlightReport before,RocketPartDefinition[] catalog)
        {
            if(before==null)return "第一份基准 · 下次只改一项，看看差别";
            if(!ComparableExperiment(before))return "本次测量已保留 · 对照条件不足，建议原样复测";
            var changes=ChangesFrom(before,catalog);
            if(changes.Count==0)return "原样复测 · 检查这次能否重复上次的表现";
            var details=new List<string>();
            foreach(string change in changes)
            {
                if(change=="气体")details.Add("气体 "+RocketGasDefinition.Get(before.launchSpec.gasId).title+" → "+RocketGasDefinition.Get(launchSpec.gasId).title);
                else if(change=="液量")details.Add("液量 "+(before.launchSpec.fill*100).ToString("F0")+"% → "+(launchSpec.fill*100).ToString("F0")+"%");
                else if(change=="气压档位")details.Add("充气档 "+(before.design.power*100).ToString("F0")+" → "+(design.power*100).ToString("F0"));
                else if(change=="气压调校")details.Add("气压 "+before.launchSpec.pressure.ToString("F0")+" → "+launchSpec.pressure.ToString("F0")+" 格");
                else if(change=="发射角")details.Add("发射角 "+before.design.launchAngle.ToString("F0")+"° → "+design.launchAngle.ToString("F0")+"°");
                else details.Add(change);
            }
            return string.Join(" · ",details)+(changes.Count==1?" · 其余设定相同":"");
        }
        public string ExperimentMeasurements(FlightReport before)
        {
            if(!ComparableExperiment(before))return "起飞 "+(launchMass*1000).ToString("F0")+" g · 水推 "+waterPoweredDuration.ToString("F2")+" s / 气推 "+gasPoweredDuration.ToString("F2")+" s";
            return "较上次：高度 "+(peak-before.peak).ToString("+0.0;-0.0;0.0")+" m · 质量 "+((launchMass-before.launchMass)*1000).ToString("+0;-0;0")+" g · 推进 "+(poweredDuration-before.poweredDuration).ToString("+0.00;-0.00;0.00")+" s";
        }
        public List<FlightMoment> ExperimentMoments(RocketPartDefinition[] catalog=null)
        {
            var selected=new List<FlightEvent>();
            void Take(FlightEvent e){if(e!=null&&!selected.Contains(e))selected.Add(e);}
            Take(events.Find(e=>e.kind=="PROPULSION_ENDED"));Take(events.Find(e=>e.kind=="APOGEE"));
            Take(events.Find(e=>e.kind=="RECOVERY_DEPLOYED"));Take(events.Find(e=>e.kind=="MATERIAL_DAMAGED"));
            Take(events.Find(e=>e.kind=="MATERIAL_CONSUMED"));
            var failure=events.Find(e=>e.kind=="PART_DETACHED"||e.kind=="CONNECTION_FAILED"||e.kind=="TANK_BURST"||e.kind=="BOTTLE_BURST");
            Take(failure??events.Find(e=>e.kind=="AUTO_SEPARATED")??events.Find(e=>e.kind=="STAGE_STARTED")??events.Find(e=>e.kind=="GAS_DISCHARGE_STARTED")??events.Find(e=>e.kind=="WATER_CONTACT"));
            var moments=new List<FlightMoment>();
            foreach(var e in selected.OrderBy(e=>e.time))
            {
                string part=e.partId;
                if(catalog!=null)
                {
                    var node=design?.nodes?.Find(n=>n.instanceId==part);var definition=Array.Find(catalog,d=>d.id==(node?.definitionId??part));
                    part=definition?definition.title:null;
                }
                string title=e.kind=="PROPULSION_ENDED"?"推进结束":e.kind=="APOGEE"?"到达最高点":e.kind=="AUTO_SEPARATED"?"自动分离":e.kind=="STAGE_STARTED"?"副瓶启动":e.kind=="WATER_CONTACT"?"接触湖水":e.kind=="GAS_DISCHARGE_STARTED"?RocketGasDefinition.Get(launchSpec.gasId).title+"开始排出":
                    e.kind=="RECOVERY_DEPLOYED"?"回收器展开":e.kind=="MATERIAL_CONSUMED"?"一次性材料已使用":e.kind=="MATERIAL_DAMAGED"?"接地冲击损坏":e.kind=="PART_DETACHED"?(part??"尾翼")+"脱落":e.kind=="CONNECTION_FAILED"?(part??"连接件")+"失效":(part??"瓶体")+"爆裂";
                moments.Add(new FlightMoment{measurement=e,title=title,number=moments.Count+1});
            }
            return moments;
        }
    }
}
