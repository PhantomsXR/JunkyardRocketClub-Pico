#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed class HeightBalanceSweep:MonoBehaviour
    {
        [Serializable] public sealed class Recipe
        {public string bottle,nozzle,fin,nose,tape;public int fins=3,cost,unlock;public float fill,pressure,peak,mass,target;}
        [Serializable] sealed class Outcome {public bool passed;public int scanned,physicsVersion,progressionVersion;public List<Recipe> bestByBottle=new List<Recipe>();public List<Recipe> candidates=new List<Recipe>();}
        public void Begin()=>StartCoroutine(Run());
        IEnumerator Run()
        {
            yield return null;var s=FindAnyObjectByType<WorkshopSession>();var catalog=s.shop.catalog;var outcome=new Outcome{physicsVersion=FlightReport.CurrentPhysicsVersion,progressionVersion=1};var rows=new List<Recipe>();
            RocketPartDefinition D(string id)=>catalog.First(d=>d.id==id);
            foreach(var b in catalog.Where(d=>d.kind==PartKind.Bottle))
            foreach(string nozzle in new[]{"P01","P02","P03","P04"})foreach(string fin in new[]{"F01","F03","F04","F05"})
            foreach(string nose in new[]{"N01","N02"})foreach(string tape in new[]{"","R02"})
            foreach(float fill in new[]{.15f,.3f,.45f,.6f})foreach(float ratio in new[]{.8f,1f,1.15f})
            {
                var n=D(nozzle);var f=D(fin);var top=D(nose);var r=tape.Length>0?D(tape):null;
                float mass=b.mass+n.mass+f.mass*3+top.mass+(r?r.mass:0),strength=b.strength+(r?r.strength:0),pressure=Mathf.Min(HeightCareerRules.Active.maximumPressure,strength*ratio);
                if(pressure>f.strength*1.2f||mass+b.capacity*fill>HeightCareerRules.Active.maximumMass)continue;
                var spec=new RocketSpec{dryMass=mass,capacityLitres=b.capacity,fill=fill,pressure=pressure,strength=strength,hasNozzle=true,nozzleArea=n.nozzleArea,finCount=3,finStrength=f.strength,drag=(b.drag+f.drag*3)*top.drag,
                    stability=Mathf.Clamp01(3*f.finArea*24*1.06818f),dryMoment=Vector3.up*(top.mass*b.height*.5f-f.mass*3*b.height*.25f-n.mass*(b.height*.5f+.03f)-(r?r.mass*.08f:0)),
                    units=new[]{new PropulsionUnitSpec{id="root",capacity=b.capacity,nozzleArea=n.nozzleArea,strength=strength,height=b.height,position=Vector3.down*(b.height*.5f+.03f)}}};
                var flight=new RocketFlight(spec);for(int i=0;i<5000&&!flight.finished;i++)flight.Step(1f/72);
                rows.Add(new Recipe{bottle=b.id,nozzle=n.id,fin=f.id,nose=top.id,tape=tape,fill=fill,pressure=pressure,peak=flight.peak,mass=mass+b.capacity*fill,
                    cost=b.buildCost+n.buildCost+f.buildCost*3+top.buildCost+(r?r.buildCost:0),unlock=Mathf.Max(ClubProgress.RequiredMilestones(b),ClubProgress.RequiredMilestones(n),ClubProgress.RequiredMilestones(f),ClubProgress.RequiredMilestones(top),r?ClubProgress.RequiredMilestones(r):0)});
                if(rows.Count%32==0)yield return null;
            }
            outcome.scanned=rows.Count;outcome.bestByBottle=rows.GroupBy(r=>r.bottle).Select(g=>g.OrderByDescending(r=>r.peak).First()).ToList();
            foreach(var stage in HeightCareerRules.Active.milestones.Select((m,i)=>(m,i)))
                foreach(var recipe in rows.Where(r=>r.unlock<=stage.i&&r.peak>=stage.m.height*1.03f).GroupBy(r=>r.bottle).Select(g=>g.OrderBy(r=>r.cost).ThenBy(r=>r.pressure).First()).OrderBy(r=>r.cost).Take(2))
                {var copy=JsonUtility.FromJson<Recipe>(JsonUtility.ToJson(recipe));copy.target=stage.m.height;outcome.candidates.Add(copy);}
            outcome.passed=rows.Count>1000&&rows.All(r=>float.IsFinite(r.peak))&&outcome.candidates.Count==HeightCareerRules.Active.milestones.Length*2;Directory.CreateDirectory("Builds/Validation/HeightBalance");
            File.WriteAllText("Builds/Validation/HeightBalance/sweep.json",JsonUtility.ToJson(outcome,true));Debug.Log("HEIGHT BALANCE SWEEP "+rows.Count+" samples / max "+rows.Max(r=>r.peak));
            UnityEditor.EditorApplication.isPlaying=false;
        }
    }
}
#endif
