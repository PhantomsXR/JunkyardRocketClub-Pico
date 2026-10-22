using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    public static class WorkshopValidation
    {
        [Serializable] public class ScanRow {public string build;public float fill,pressure,peak;public string failure;}
        [Serializable] public class ValidationReport {public bool passed;public string simulation,economy;public List<ScanRow> scans=new List<ScanRow>();}
        static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
        public static string Run()
        {
            var report=new ValidationReport{simulation=CoreBuilder.ValidateSimulation()};
            var defs=UnityEditor.AssetDatabase.FindAssets("t:RocketPartDefinition",new[]{"Assets/JunkyardRocketClub/Data/Parts"}).Select(g=>UnityEditor.AssetDatabase.LoadAssetAtPath<RocketPartDefinition>(UnityEditor.AssetDatabase.GUIDToAssetPath(g))).ToArray();Check(defs.Length==24,"Catalog must have 24 entries");Check(defs.Select(p=>p.id).Distinct().Count()==24,"Part IDs collide");
            RocketPartDefinition D(string prefix)=>defs.First(p=>p.id.StartsWith(prefix));
            RocketSpec Build(string bottle,string nose,string fin,string nozzle,float water,float ratio)
            {
                var b=D(bottle);var n=D(nose);var f=D(fin);var z=D(nozzle);
                return new RocketSpec{dryMass=b.mass+n.mass+3*f.mass+z.mass,capacityLitres=b.capacity,fill=water,pressure=b.strength*ratio,drag=(b.drag+3*f.drag)*n.drag,strength=b.strength,stability=Mathf.Clamp01(3*f.finArea*24),nozzleArea=z.nozzleArea,finCount=3,finStrength=f.strength,hasNozzle=true};
            }
            float Sim(RocketSpec s,out string failure){var flight=new RocketFlight(s);for(int i=0;i<2500&&!flight.finished;i++)flight.Step(.01f);Check(flight.finished,"Scan timed out");failure=flight.failure;return flight.peak;}
            foreach(var build in new[]{new[]{"01","03","04","06","LIGHT"},new[]{"02","14","17","20","STABLE"},new[]{"10","15","19","06","LONG BURN"},new[]{"12","15","19","07","RACER"}})
                foreach(float fill in new[]{0,.15f,.3f,.5f,.85f})foreach(float ratio in new[]{.6f,.9f,1.1f})
                {var spec=Build(build[0],build[1],build[2],build[3],fill,ratio);float h=Sim(spec,out var failure);report.scans.Add(new ScanRow{build=build[4],fill=fill,pressure=spec.pressure,peak=h,failure=failure});}
            Check(report.scans.Any(r=>r.build=="LIGHT"&&r.peak>=10&&r.failure==null),"Starter cannot reach target 1");
            Check(report.scans.Any(r=>r.build=="RACER"&&r.peak>=160&&r.failure==null),"Final target is unreachable");
            string savePath=Path.GetFullPath("Builds/Validation/economy-test.json");Directory.CreateDirectory(Path.GetDirectoryName(savePath));
            foreach(var ext in new[]{"",".bak",".tmp"})if(File.Exists(savePath+ext))File.Delete(savePath+ext);
            var progress=new ClubProgress(savePath);int earned=progress.Settle("one",25,false);int coins=progress.data.coins;
            Check(earned>0&&progress.data.goals==2,"Milestone rewards failed");Check(progress.Settle("one",25,false)==0&&progress.data.coins==coins,"Duplicate payout");
            Check(progress.Settle("two",25,false)==3,"Repeated altitude grants record again");
            var locked=D("12");Check(!progress.Buy(locked),"Locked purchase accepted");
            var card=D("16");Check(progress.Buy(card),"Affordable purchase failed");coins=progress.data.coins;Check(progress.Buy(card)&&progress.data.coins==coins,"Owned part charged twice");
            progress.Save();File.WriteAllText(savePath,"{broken-save");var recovered=new ClubProgress(savePath);Check(recovered.Owns(card)&&recovered.data.coins==coins,"Backup recovery failed");
            recovered.data.blueprint.Add(new BlueprintPart{id="01_bottle_small",slot=-1});recovered.Save();var loaded=new ClubProgress(savePath);Check(loaded.data.blueprint.Count==1,"Blueprint did not persist");
            report.economy="PASS: milestone payout, duplicate settlement, bounded record payout, locked/owned purchases, corrupt-save backup recovery, blueprint persistence";
            report.passed=true;File.WriteAllText("Builds/Validation/editor-validation.json",JsonUtility.ToJson(report,true));
            return report.simulation+"\n"+report.economy+"\n60 flight configurations; final target reachable.";
        }
    }
}
