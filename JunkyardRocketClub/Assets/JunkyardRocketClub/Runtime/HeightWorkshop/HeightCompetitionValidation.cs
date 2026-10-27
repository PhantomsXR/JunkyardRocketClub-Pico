#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed class HeightCompetitionValidation:MonoBehaviour
    {
        [Serializable] public sealed class Candidate
        {public string family;public SavedDesign design;public int cost;public float mass,peak;public string[] materials;}
        [Serializable] public sealed class Benchmark
        {public string pool;public string[] allowedMaterials;public int budget;public float maxMass,maxPressure;public Candidate winner,runnerUp;}
        [Serializable] public sealed class Outcome
        {public int physicsVersion=FlightReport.CurrentPhysicsVersion;public string liquid="water";public int scanned;public string error;public List<Candidate> familyBest=new List<Candidate>();public List<Benchmark> distinctWinners=new List<Benchmark>();}
        WorkshopSession s;HeightWorkshop club;ClubProgress original;Outcome outcome=new Outcome();List<Candidate> rows=new List<Candidate>();
        public void Begin()=>StartCoroutine(Driver());
        IEnumerator Driver()
        {
            yield return null;yield return null;s=FindAnyObjectByType<WorkshopSession>();club=s.heightWorkshop;original=s.progress;
            string path=Path.GetFullPath("Builds/Validation/HeightBalance/runs/"+Guid.NewGuid().ToString("N")+"/competition-save.json");Directory.CreateDirectory(Path.GetDirectoryName(path));
            s.ClearAssembly();s.progress=new ClubProgress(path,true);s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();s.progress.data.tutorialSkipped=true;
            var run=Run();while(true){bool more=false;object next=null;try{more=run.MoveNext();if(more)next=run.Current;}catch(Exception e){outcome.error=e.ToString();break;}if(!more)break;yield return next;}
            outcome.scanned=rows.Count;outcome.familyBest=rows.GroupBy(r=>r.family).Select(g=>g.OrderByDescending(r=>r.peak).First()).ToList();
            var pools=new Dictionary<string,string[]>{{"完整材料池",s.shop.catalog.Select(d=>d.id).ToArray()},{"小瓶材料池",s.shop.catalog.Where(d=>d.kind!=PartKind.Bottle||new[]{"B01","B02"}.Contains(d.id)).Select(d=>d.id).ToArray()},{"轻瓶材料池",s.shop.catalog.Where(d=>d.kind!=PartKind.Bottle||d.id=="B01").Select(d=>d.id).ToArray()},{"基础喷口池",s.shop.catalog.Where(d=>d.kind!=PartKind.Nozzle||d.id=="P01").Select(d=>d.id).ToArray()}};
            pools.Add("共同商店：小瓶与并联架",s.shop.catalog.Where(d=>(d.kind!=PartKind.Bottle||new[]{"B01","B02","B03"}.Contains(d.id))&&(d.kind!=PartKind.Connector||d.id=="J03")).Select(d=>d.id).ToArray());
            pools.Add("共同商店：细长瓶",s.shop.catalog.Where(d=>(d.kind!=PartKind.Bottle||new[]{"B01","B02","B07"}.Contains(d.id))&&d.kind!=PartKind.Connector).Select(d=>d.id).ToArray());
            var found=new Dictionary<string,Benchmark>();
            foreach(var pool in pools)foreach(float pressure in new[]{12f,18f,24f,48f,72f,120f,220f})foreach(float mass in new[]{.2f,.35f,.5f,.8f,1.2f,2f})foreach(int budget in new[]{30,45,60,80,110,150,220})
            {
                var eligible=rows.Where(r=>r.cost<=budget&&r.mass<=mass&&r.design.preparedPressure<=pressure&&r.materials.All(id=>pool.Value.Contains(id))).OrderByDescending(r=>r.peak).ToList();
                if(eligible.Count<2)continue;var winner=eligible[0];var runner=eligible.FirstOrDefault(r=>r.family!=winner.family);if(runner==null||winner.peak<runner.peak*1.03f)continue;
                if(!found.TryGetValue(winner.family,out var old)||winner.peak-runner.peak>old.winner.peak-old.runnerUp.peak)found[winner.family]=new Benchmark{pool=pool.Key,allowedMaterials=pool.Value,budget=budget,maxMass=mass,maxPressure=pressure,winner=winner,runnerUp=runner};
            }
            outcome.distinctWinners=found.Values.ToList();
            File.WriteAllText("Builds/Validation/HeightBalance/competition.json",JsonUtility.ToJson(outcome,true));s.ClearAssembly();s.progress=original;
            Debug.Log("HEIGHT COMPETITION "+rows.Count+" samples / "+outcome.distinctWinners.Count+" winning families / "+outcome.error);UnityEditor.EditorApplication.isPlaying=false;
        }
        RocketPartDefinition D(string id)=>s.shop.catalog.First(d=>d.id==id);
        BuildNode Last=>club.Build.Nodes.Last();
        void Core(string b,string nozzle,string fin)
        {s.ClearAssembly();s.liquid=WorkshopAssets.Active.liquids.First(d=>d.id=="water");club.RestorePreparation(0);s.fill=.3f;s.nozzleMode=1;club.Install(D(b),1);club.Install(D(nozzle),1);club.Install(D(fin),3);}
        string Add(string id,string target="root")
        {if(!club.Build.Add(D(id),target))throw new Exception("Cannot build "+id+" / "+s.Notice);return Last.instanceId;}
        void Scan(string family)
        {
            if(!club.AssemblyReady)throw new Exception("Invalid benchmark / "+s.Notice);var snapshot=s.CaptureDesign();var setup=s.Evaluate();var materials=snapshot.pieces.Select(p=>p.id).Concat(snapshot.nodes.Select(n=>n.definitionId)).ToArray();
            float limit=Mathf.Min(setup.strength,setup.units.Min(u=>u.strength));
            foreach(float fill in new[]{.15f,.3f,.45f})foreach(float pressure in new[]{12f,18f,24f,48f,Mathf.Round(limit*.85f),Mathf.Round(Mathf.Min(220,limit*1.15f))}.Distinct())
            {
                if(pressure>setup.finStrength*1.2f)continue;var spec=setup;spec.fill=fill;spec.pressure=pressure;float mass=spec.dryMass+spec.capacityLitres*fill*spec.liquidDensity;if(mass>2)continue;
                var model=new RocketFlight(spec);for(int step=0;step<5000&&!model.finished;step++)model.Step(1f/72);
                if(model.AutomaticEvents.Any(e=>e.kind=="CONNECTION_FAILED"||e.kind=="TANK_BURST"))continue;
                var design=snapshot.Copy();design.fill=fill;design.preparedPressure=pressure;rows.Add(new Candidate{family=family,design=design,cost=s.BuildCost,mass=mass,peak=model.peak,materials=materials});
            }
        }
        IEnumerator Run()
        {
            foreach(string bottle in new[]{"B01","B02","B03","B04","B05","B06","B07","B08"})foreach(string nozzle in new[]{"P01","P02","P03"})foreach(string fin in new[]{"F01","F03","F04","F05"})
            {
                Core(bottle,nozzle,fin);Scan(bottle=="B07"&&fin=="F05"?"低阻单瓶":D(bottle).capacity<=.5f?"轻量单瓶":"高容量单瓶");club.Install(D("N02"),1);Scan(bottle=="B07"&&fin=="F05"?"低阻单瓶":D(bottle).capacity<=.5f?"轻量单瓶":"高容量单瓶");yield return null;
            }
            foreach(string bottle in new[]{"B01","B02","B03","B04","B06"})foreach(string nozzle in new[]{"P01","P02","P03"})foreach(int extra in new[]{1,2,3})foreach(string fin in new[]{"F01","F03","F04","F05"})
            {
                Core(bottle,nozzle,fin);string target="root";for(int i=0;i<extra;i++){string joint=Add("J01",target);string body=Add(bottle,joint+"/upper");target=body+"/top";}Add("N02",target);Scan("串联储压");yield return null;
            }
            foreach(string bottle in new[]{"B01","B02","B04","B06"})foreach(string side in new[]{"B01","B02","B03","B04","B06","B08"})foreach(string nozzle in new[]{"P01","P02","P03"})foreach(string fin in new[]{"F01","F03","F04","F05"})
            {
                Core(bottle,nozzle,fin);club.Install(D("N02"),1);string rack=Add("J03");foreach(string socket in new[]{"left","right"}){string body=Add(side,rack+"/"+socket);Add(nozzle,body+"/bottom");Add("N02",body+"/top");}Scan("并联推进");yield return null;
            }
            foreach(string bottle in new[]{"B01","B02","B04","B06"})foreach(string side in new[]{"B01","B02","B06"})foreach(string nozzle in new[]{"P01","P02"})foreach(float delay in new[]{0f,.4f})foreach(float separation in new[]{.7f,1.4f})foreach(string fin in new[]{"F01","F03","F04","F05"})
            {
                Core(bottle,nozzle,fin);string release=Add("J04");string body=Add(side,release+"/upper");Add(nozzle,body+"/bottom");Add("N02",body+"/top");club.Build.SetTiming(release,delay,separation,true);Scan("自动分级");yield return null;
            }
        }
    }
}
#endif
